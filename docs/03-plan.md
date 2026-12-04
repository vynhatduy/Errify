# 03 — Kế hoạch triển khai (Plan)

**Tech Stack:** .NET 8 (Web API & Blazor WebAssembly/Auto), PostgreSQL, Redis, Docker.
**Đội ngũ (AI Agents):** Command Center (Orchestrator) + 4 Sub-agents (1: DevOps, 2: Backend, 3: Frontend, 4: Reviewer).
**Phụ thuộc:** `02-spec-addendum.md`, `rules/*`

---

## 1. Nguyên tắc triển khai & Quy trình làm việc

1. **TDD Tuyệt đối (Bắt buộc với Agent 2):** 🔴 Red (Test fail) → 🟢 Green (Code pass) → 🔵 Refactor. Mọi PR không có bằng chứng test đỏ sẽ bị loại.
2. **Quy trình Điều phối (Orchestrator):** User ➔ Command Center (Phân tích & Chọn Model/Skill) ➔ Giao việc cho Agent (1,2,3) ➔ Báo cáo ➔ Command Center / Agent 4 Review ➔ Hoàn thành.
3. **Changelog & GitHub Push:** 
   - Mọi thay đổi về cấu trúc, spec, hoặc hoàn thành một cụm tính năng **bắt buộc phải ghi vào `CHANGELOG.md`**.
   - Trước khi push lên GitHub, toàn bộ code phải qua bước kiểm toán của **Agent 4 (Reviewer)** và chạy `make test` thành công (0 lỗi, 0 cảnh báo).
4. **Walking skeleton trước:** Lát cắt mỏng chạy end-to-end (UI → API → DB → test → CI) phải được dựng xong ở Phase 0 trước khi làm tính năng.
5. **Rule-first, AI sau:** Ở Phase 1, dùng `FakeAiProvider` để hoàn thiện UI/Flow. AI thật (OpenAI/Anthropic) được bật bằng file config ở Phase 2.

---

## 2. Tổng quan các Phase

### Phase 0 — Foundation (Agent 1 & 2)
**Mục tiêu:** Bất kỳ ai clone repo đều chạy được `make up` và `make test`.
**Phạm vi:** Clean Architecture Scaffolding, Docker Compose (Postgres, Redis, API, Blazor), Shared Kernel (Result, ProblemDetails), Outbox/Inbox skeleton.

### Phase 1 — Core Learning Engine & Admin Portal (MVP)
**Mục tiêu:** User luyện tập → Engine ghi nhận lỗi → Hệ thống quản trị nội dung.
**Phạm vi:** 
- Auth (Zero-PII mặc định, không giới hạn tuổi/trình độ).
- Content Model & AI Gateway (FakeProvider).
- Admin Portal (Import JSON/MD, Tạo câu hỏi, Nút bấm AI sinh tự động).
- Blazor Practice UI (MC, Guided, FreeText) & Session Flow.

### Phase 2 — Personalized Learning (AI thật & Thuật toán)
**Mục tiêu:** Cá nhân hóa lộ trình, bật AI thật.
**Phạm vi:** Bật Real AI Provider, Mastery v2, SRS Scheduler, Adaptive Priority, Golden Dataset E2E test.

### Phase 2.5 — Signal-Cluster Reflex Trainer (Single-Card Flow & Admin CRUD)
**Mục tiêu:** Rèn phản xạ biến đổi động từ/cấu trúc tự động theo cụm dấu hiệu nhận biết (`SignalTag`) với luồng tập trung **từng câu một (Single-Card Sequential Flow)**, sửa lỗi tức thì tại chỗ, ôn lại câu sai cuối phiên và công cụ quản trị dữ liệu Reflex cho Admin.
**Phạm vi:**
- **Ngân hàng câu hỏi Reflex (`QuestionBank`):** Thực thể `ReflexQuestion` lưu `SentenceTemplate`, `BaseVerb`, `CorrectAnswer`, `SignalTag`, `TenseGroup` (`PastSimple` / `PresentSimple`), `RuleVi`, `IsIrregular`; seed bộ mẫu chuẩn (bao gồm cặp đối chiếu `She cooked <yesterday>` / `She cooks <every day>` và động từ bất quy tắc `go/went`, `eat/ate`, `see/saw`, `take/took`).
- **Admin Reflex CRUD & JSON Import (`/api/v1/admin/reflex-questions`, `/admin`):** Phân quyền `AdminOnly`; hỗ trợ danh sách/lọc, thêm/sửa/xóa, tải `reflex-questions-template.json` mẫu và import hàng loạt kèm báo lỗi chi tiết theo từng dòng/mục.
- **Phiên phản xạ & Chấm tức thì (`Learning` & `Errify.Api`):** Sinh phiên 16 câu theo trình tự `Blocked Past (4) -> Blocked Present (4) -> Mixed (8)` tuân thủ `INV-01` (không lộ đáp án/quy tắc trước khi chấm). Chấm từng câu không phân biệt hoa/thường (`Trim()`); sai lần đầu ghi nhận 1 nhãn lỗi thì chuẩn vào `ErrorAnalysis` qua Outbox (`INV-16`), bắt gõ lại đúng mới mở khóa câu kế tiếp, đồng thời khử trùng câu sai đưa xuống cuối phiên để ôn lại 1 lần; tổng kết điểm pha Mixed, trung vị thời gian phản xạ (giây/câu) và danh sách câu đã sai.
- **Blazor UI (`/reflex` & `/admin`):** `/reflex` chỉ render 1 câu duy nhất tại trung tâm kèm thanh tiến độ `Câu X/Y`, auto-focus, nhấn `Enter` liên tục; `/admin` bổ sung tab **Luyện phản xạ** với CRUD + Tải JSON mẫu + Import JSON.

### Phase 3 & 4 — Advanced AI & Gamification
**Phạm vi:** AI free-text chấm điểm, Dịch thuật, Chatbot theo lượt, Leaderboard, Achievements, Public Profile.

---

## 3. Definition of Ready (DoR) & Definition of Done (DoD)

**DoR (Khi nào giao Task cho Agent):**
- Có mô tả rõ ràng, model LLM chỉ định (Sonnet/GPT cho UI/Boilerplate; Opus/Neon cho Core Logic).
- Có danh sách RED tests dự kiến.

**DoD (Khi nào Task hoàn thành):**
- [ ] Có commit 🔴 red trước commit 🟢 green.
- [ ] Agent 4 (Reviewer) đánh giá PASS (không vi phạm ranh giới module, không lộ DTO đáp án INV-01).
- [ ] Ghi chú thay đổi vào `CHANGELOG.md`.
- [ ] Lệnh `make test` chạy qua 100%. Code đã được push lên nhánh tương ứng trên GitHub.