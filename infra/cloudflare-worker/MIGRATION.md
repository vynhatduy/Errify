# Hướng dẫn Migrate Errify từ Backup VPS lên Cloudflare Workers + Containers

Tài liệu này hướng dẫn từng bước chuyển toàn bộ dữ liệu backup từ VPS cũ (`postgres.sql.gz`, `redis_dump.rdb`, `errify_dictation_audio.tar.gz`, `errify_web_dataprotection.tar.gz`, `.env.prod`) sang **Cloudflare Workers + Cloudflare Containers**, **Managed PostgreSQL (Neon/Supabase)**, **Cloudflare R2**, và **Upstash Redis TLS (tùy chọn)**.

---

## 1. Kiến trúc & Lưu ý quan trọng

- **Cloudflare Workers + Containers (Phương án A):**
  - `ErrifyApiContainer` chạy `src/Host/Errify.Api/Dockerfile` (`basic`: 1/4 vCPU, 1 GiB RAM, 4 GB disk).
  - `ErrifyWebContainer` chạy `src/Host/Errify.Web/Dockerfile` (`basic`: 1/4 vCPU, 1 GiB RAM, 4 GB disk).
  - Cả hai ghim về singleton Durable Object `"primary"` để giữ circuit Blazor (`/_blazor`) và tránh chạy trùng `OutboxProcessor`.
  - `Errify.Web` gọi nội bộ sang `Errify.Api` qua `interceptOutboundHttp("api.internal", ApiGateway)`. Nếu kiểm thử staging thấy WebSocket SignalR qua outbound intercept không ổn định, đổi `ApiSettings__BaseUrl` trong `buildWebEnv()` sang `https://api.errify.io.vn`.
- **Về Cloudflare Hyperdrive:**
  - Hyperdrive là binding trong V8 Isolate (`env.HYPERDRIVE.connectionString`), **không** cấp socket TCP trực tiếp cho `Npgsql` bên trong Container.
  - Vì vậy `Errify.Api` kết nối thẳng tới Managed PostgreSQL (Neon hoặc Supabase) qua TLS (`SSL Mode=Require`, pool mặc định `15` kết nối cho serverless).
  - Mục `[[hyperdrive]]` trong `wrangler.toml` được giữ sẵn dạng comment nếu sau này bổ sung route đọc edge chạy trực tiếp trong Worker V8 Isolate.
- **Yêu cầu gói Cloudflare:** Gói **Workers Paid** (\$5/tháng) là bắt buộc để dùng Cloudflare Containers.
  - Scale-to-zero (~4h/ngày hoạt động): ước tính ~\$7.1/tháng (đã gồm \$5 nền tảng).
  - Always-warm (bật `[triggers] crons = ["*/5 * * * *"]` để `OutboxProcessor` chạy liên tục): ước tính ~\$19.5/tháng (đã gồm \$5 nền tảng).

---

## 2. Bước 1 — Restore PostgreSQL (`postgres.sql.gz`) lên Neon / Supabase

1. Tạo project PostgreSQL 16 mới trên **Neon** hoặc **Supabase** (ưu tiên region gần người dùng Việt Nam như Singapore `ap-southeast-1`).
2. Lấy connection string dạng URI (`postgresql://USER:PASSWORD@HOST:5432/DATABASE?sslmode=require`).
3. Restore bản backup (không lộ mật khẩu trên lịch sử shell — truyền qua biến môi trường `DATABASE_URL`):

```bash
gunzip -c postgres.sql.gz | psql "$DATABASE_URL" -v ON_ERROR_STOP=1
```

4. Kiểm tra đủ bảng migration của cả 12 DbContext (`outbox`, `identity`, `user_profile`, `question_bank`, `learning`, `error_analysis`, `adaptive_learning`, `gamification`, `notifications`, `ai_integration`, `analytics`, `dictation`):

```bash
psql "$DATABASE_URL" -c "\dn"
psql "$DATABASE_URL" -c "SELECT count(*) FROM dictation.dictation_items;"
```

5. Chạy thử kiểm tra migration schema ở chế độ `--migrate-only` (tùy chọn, sau khi build image):

```bash
docker run --rm \
  -e ConnectionStrings__Postgres="$DATABASE_URL" \
  -e Database__DefaultMaxPoolSize=15 \
  -e Database__SslMode=Require \
  errify-api:local --migrate-only
```

---

## 3. Bước 2 — Upload Audio Dictation (`errify_dictation_audio.tar.gz`) lên Cloudflare R2

1. Tạo R2 bucket mới (ví dụ: `errify-dictation-audio`) trên Cloudflare Dashboard (giữ **private**, không bắt buộc bật public access).
2. Tạo R2 API Token với quyền **Object Read & Write** trên bucket `errify-dictation-audio`. Ghi lại:
   - `R2_ACCOUNT_ID`
   - `R2_ACCESS_KEY_ID`
   - `R2_SECRET_ACCESS_KEY`
3. Giải nén và đồng bộ giữ nguyên cấu trúc key `{packId:N}/{guid:N}.mp3`:

```bash
mkdir -p ./tmp-dictation-audio
tar -xzf errify_dictation_audio.tar.gz -C ./tmp-dictation-audio

# Nếu bên trong có thư mục gốc dictation-audio/, trỏ vào thư mục chứa các folder packId:
AWS_ACCESS_KEY_ID="$R2_ACCESS_KEY_ID" \
AWS_SECRET_ACCESS_KEY="$R2_SECRET_ACCESS_KEY" \
AWS_DEFAULT_REGION="auto" \
aws s3 sync ./tmp-dictation-audio "s3://errify-dictation-audio/" \
  --endpoint-url "https://${R2_ACCOUNT_ID}.r2.cloudflarestorage.com"
```

4. Kiểm tra một key mẫu khớp cột `audio_storage_key` trong DB:

```bash
psql "$DATABASE_URL" -c "SELECT audio_storage_key FROM dictation.dictation_items LIMIT 3;"
AWS_ACCESS_KEY_ID="$R2_ACCESS_KEY_ID" \
AWS_SECRET_ACCESS_KEY="$R2_SECRET_ACCESS_KEY" \
aws s3 ls "s3://errify-dictation-audio/" \
  --endpoint-url "https://${R2_ACCOUNT_ID}.r2.cloudflarestorage.com" | head -n 10
```

5. Xóa thư mục tạm sau khi kiểm tra xong: `rm -rf ./tmp-dictation-audio`.

---

## 4. Bước 3 — Upload DataProtection Keys (`errify_web_dataprotection.tar.gz`) lên R2

`Errify.Web` sử dụng `R2XmlRepository` để lưu key ring dưới prefix `dataprotection/errify-web/` (không cần DB trên Web):

```bash
mkdir -p ./tmp-dataprotection
tar -xzf errify_web_dataprotection.tar.gz -C ./tmp-dataprotection

AWS_ACCESS_KEY_ID="$R2_ACCESS_KEY_ID" \
AWS_SECRET_ACCESS_KEY="$R2_SECRET_ACCESS_KEY" \
AWS_DEFAULT_REGION="auto" \
aws s3 sync ./tmp-dataprotection "s3://errify-dictation-audio/dataprotection/errify-web/" \
  --endpoint-url "https://${R2_ACCOUNT_ID}.r2.cloudflarestorage.com" \
  --exclude "*" --include "*.xml"

rm -rf ./tmp-dataprotection
```

> Lưu ý: JWT Auth Cookie được ký bằng `JWT_SIGNING_KEY`, nên người dùng chỉ giữ phiên mượt khi giữ nguyên `JWT_SIGNING_KEY` từ `.env.prod`. Upload các tệp `.xml` DataProtection giúp giữ nguyên Antiforgery tokens và mọi cookie bảo vệ của ASP.NET Core.

---

## 5. Bước 4 — Xử lý Redis (`redis_dump.rdb`)

Redis trong Errify chỉ lưu cache TTL (audio TTS 30 ngày, context gia sư AI 15 phút), nên **không bắt buộc import `redis_dump.rdb`**.

- **Lựa chọn 1 (Mặc định tiết kiệm — Tắt Redis ngoài):** Giữ `REDIS_ENABLED = "false"` trong `wrangler.toml`. Ứng dụng tự động dùng `AddDistributedMemoryCache()`.
- **Lựa chọn 2 (Upstash Redis TLS):** Tạo database Upstash Redis (region Singapore), lấy URI `rediss://default:<TOKEN>@<HOST>.upstash.io:6379`, đặt `REDIS_ENABLED = "true"` trong `wrangler.toml`, và nạp `REDIS_CONNECTION_STRING` qua `wrangler secret put`. Hệ thống tự parse `rediss://` và fallback an toàn nếu Redis lỗi.

---

## 6. Bước 5 — (Tùy chọn) Tạo Hyperdrive cho route edge tương lai

```bash
cd infra/cloudflare-worker
npx wrangler hyperdrive create errify-pg-edge \
  --connection-string="$DATABASE_URL"
```

Gắn ID trả về vào khối `[[hyperdrive]]` đang comment trong `wrangler.toml` khi triển khai endpoint đọc trực tiếp trên Worker V8 Isolate.

---

## 7. Bước 6 — Nạp Secret & Deploy Worker

Chuyển vào thư mục Worker và cài dependencies:

```bash
cd infra/cloudflare-worker
npm install
npx wrangler login
```

Nạp đầy đủ secrets (lấy giá trị từ `.env.prod`, **không** commit vào Git):

```bash
npx wrangler secret put POSTGRES_CONNECTION_STRING
npx wrangler secret put JWT_SIGNING_KEY
npx wrangler secret put R2_ACCOUNT_ID
npx wrangler secret put R2_ACCESS_KEY_ID
npx wrangler secret put R2_SECRET_ACCESS_KEY

# Tùy chọn theo cấu hình sử dụng:
npx wrangler secret put REDIS_CONNECTION_STRING
npx wrangler secret put AI_API_KEY
npx wrangler secret put AI_ENCRYPTION_KEY
npx wrangler secret put ADMIN_BOOTSTRAP_EMAIL
npx wrangler secret put ADMIN_BOOTSTRAP_PASSWORD
npx wrangler secret put SEQ_SERVER_URL
npx wrangler secret put SEQ_API_KEY
npx wrangler secret put OTLP_TRACES_ENDPOINT
```

Kiểm tra cấu hình và deploy:

```bash
npm run typecheck
npx wrangler deploy --dry-run
npx wrangler deploy
```

> Lưu ý: Trước khi deploy lần đầu lên domain thật, hãy gỡ bản ghi DNS cũ trỏ vào Cloudflare Tunnel của VPS để route `errify.io.vn/*` và `api.errify.io.vn/*` đi thẳng vào Worker `errify-edge`. Máy chạy `wrangler deploy` có build image cục bộ cần cài **Docker Buildx** (`docker-buildx-plugin`) vì Wrangler gọi `docker build --load`; nếu chỉ kiểm tra bundle Worker không build image, chạy `npm run dry-run:worker`.
>
> Lưu ý về `instance_type` với Durable Object-managed Containers: Wrangler 4.177+ không cho phép đặt `instance_type` / `max_instances` trực tiếp trong `[[containers]]` khi `scheduling_policy = "durable_object"`. Hãy cấu hình loại máy (`basic`: 1/4 vCPU, 1 GiB RAM, 4 GB disk) trên ứng dụng container tương ứng trong Cloudflare Dashboard/API nếu cần thay đổi mặc định.

---

## 8. Checklist Smoke Test Hậu Deploy

1. `GET https://errify.io.vn/health` và `GET https://api.errify.io.vn/health` trả `200 Healthy`.
2. `GET https://api.errify.io.vn/metrics` trả `404` (đã bị chặn ở edge).
3. Đăng nhập trên `https://errify.io.vn`, nhấn **F5** nhiều lần → phiên đăng nhập `HttpOnly; Secure; SameSite=Strict` được giữ nguyên và Refresh Token Rotation hoạt động.
4. Gọi `POST /api/v1/tutor/chat` → kiểm tra streaming SSE trả từng chunk ngay lập tức (không bị buffer).
5. Kiểm tra DevTools Network tab có kết nối WebSocket `101 Switching Protocols` cho `/_blazor` và SignalR `/hubs/notifications`.
6. Phát một bài Dictation bất kỳ và tua thanh thời gian → phản hồi `200`/`206 Partial Content` với audio đọc từ R2.
7. Khởi động lại/cập nhật container → DataProtection key ring vẫn còn trên R2, không bị mất phiên hoặc lỗi Antiforgery.
8. Kiểm tra IP thiết bị trong trang quản lý phiên (`/profile`) hiển thị đúng IP thật từ `CF-Connecting-IP` (không phải IP nội bộ `10.x` / `100.64.x`).
9. Thiết lập thêm **Cloudflare WAF / Rate Limiting Rules** cho `/api/v1/auth/*` (10 req/phút/IP) và toàn site (120 req/phút/IP) thay thế middleware rate limit của Traefik cũ.

---

## 9. Rollback về VPS cũ

Nếu gặp sự cố nghiêm trọng trong giai đoạn cutover, chỉ cần tắt route Worker trên zone `errify.io.vn` và khôi phục bản ghi DNS CNAME trỏ lại Cloudflare Tunnel của VPS cũ (vẫn giữ nguyên container và dữ liệu backup cho đến khi ổn định tối thiểu 7 ngày).
