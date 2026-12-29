# Changelog

Tất cả những thay đổi nổi bật của dự án này sẽ được ghi lại trong tệp này.
Dự án tuân thủ các nguyên tắc của Modular Monolith và TDD.

## [Fix - CD: báo lỗi rõ khi GHCR_READ_TOKEN hỏng] - 2026-12-29

### Added & Changed
- **Validate `GHCR_READ_TOKEN` từ đầu (`.github/workflows/cd.yml`):** bước "Validate deployment secrets" nay kiểm tra cả `GHCR_READ_TOKEN` cùng các secret SSH/domain/Cloudflare Tunnel, thiếu là dừng ngay trước khi SSH vào VPS thay vì lỗi giữa chừng.
- **Thông báo lỗi rõ khi đăng nhập GHCR thất bại:** đoạn `docker login ghcr.io` trên VPS được bọc kiểm tra kết quả; nếu thất bại (ví dụ `denied: denied` do token hết hạn/bị thu hồi/thiếu quyền `read:packages` như lần deploy 2026-12-28) workflow in rõ nguyên nhân khả nghi và cách khắc phục (tạo classic PAT chỉ với `read:packages`, cập nhật secret `GHCR_READ_TOKEN`, re-run failed jobs) thay vì chỉ để lại lỗi daemon khó đoán. Token rỗng cũng bị chặn với thông báo tương tự.

### Verification Status
- Kiểm chứng cú pháp YAML của `cd.yml` và mô phỏng logic đăng nhập GHCR (token rỗng / login thất bại / login thành công) bằng docker giả lập; không chạy build/test .NET vì thay đổi chỉ nằm ở workflow CD, không chạm mã nguồn ứng dụng.
## [Feat - Cloudflare Workers + Containers Migration (Stateless & Cloudflare-Ready)] - 2026-12-29

### Added & Changed
- **Chuyển đổi phương án A (Cloudflare Workers + Cloudflare Containers, giữ nguyên .NET 8 / 11 module / 12 DbContext):**
  - Gỡ bỏ phụ thuộc cứng vào Docker volume cục bộ của VPS cho audio dictation và DataProtection keys, vẫn giữ fallback local cho Dev/Test.
- **Lưu trữ Audio Dictation trên Cloudflare R2 (`Errify.Dictation.Infrastructure`):**
  - Thêm package `AWSSDK.S3` (`3.7.*`) vào `Errify.Dictation.Infrastructure.csproj` (giữ nguyên `.Domain` / `.Application` / `.Contracts` sạch theo Clean Architecture).
  - Mở rộng `DictationStorageOptions.cs` bổ sung `R2StorageOptions` đọc cả `DictationStorage:R2:*` và biến môi trường phẳng `R2_ACCOUNT_ID`, `R2_ACCESS_KEY_ID`, `R2_SECRET_ACCESS_KEY`, `R2_BUCKET_NAME`, `R2_PUBLIC_URL`, `R2_KEY_PREFIX`, `R2_SERVICE_URL`.
  - Thêm `R2DictationAudioStorage.cs` (`ForcePathStyle = true`, `AuthenticationRegion = "auto"`, `DisablePayloadSigning = true`, `DisableDefaultChecksumValidation = true`, `RequestChecksumCalculation = WHEN_REQUIRED`), buffer `OpenReadAsync` sang seekable `MemoryStream` để hỗ trợ Range/`206 Partial Content`, chống path traversal và phân trang khi `DeletePackAsync`.
  - Cập nhật `DependencyInjection.cs` tự chọn `R2DictationAudioStorage` khi đủ 4 biến R2 bắt buộc, báo lỗi sớm khi cấu hình dở dang và fallback `LocalDictationAudioStorage` khi không cấu hình R2.
- **DataProtection bền vững trên Cloudflare R2 cho `Errify.Web` (`R2XmlRepository`):**
  - Thêm `AWSSDK.S3` (`3.7.*`) vào `Errify.Web.csproj` để giữ Web stateless và zero-DB (không thêm EF Core/Npgsql).
  - Thêm `src/Host/Errify.Web/Services/Security/R2XmlRepository.cs` và `R2DataProtectionOptions` lưu key ring XML dưới prefix `dataprotection/errify-web/`, fallback `DataProtection:KeysDirectory` cho Dev/Test.
  - Cập nhật `src/Host/Errify.Web/Program.cs` đăng ký `R2XmlRepository` qua `KeyManagementOptions` và thêm dải `100.64.0.0/10` vào `ForwardedHeadersOptions.KnownNetworks`.
  - Cải tiến `BffAudioEndpoints.cs` chuyển tiếp metadata IP/User-Agent và stream trực tiếp audio (giữ nguyên status `200`/`206`).
- **Tối ưu PostgreSQL SSL/URI & Redis TLS Fallback:**
  - Nâng cấp `PostgresConnectionStringDefaults.cs` parse URI `postgres://` / `postgresql://` (Neon/Supabase), hỗ trợ `sslmode`, `channel_binding`, `defaultSslMode` và `DescribeSafeEndpoint()` ẩn mật khẩu (giữ nguyên default `MaxPoolSize=200`, `CommandTimeout=15` tương thích test cũ).
  - Thêm `RedisConnectionStringParser.cs` chuyển đổi URI `redis://` / `rediss://` (Upstash TLS) sang định dạng `StackExchange.Redis`, hỗ trợ cờ `Redis:Enabled` và không lộ mật khẩu khi URI lỗi.
  - Bọc try/catch fallback cho `IDistributedCache` trong `CachedAiAudioGenerator.cs` để sự cố Redis không làm hỏng TTS.
- **API Forwarding, CORS, Auth Cookie Domain & Dockerignore:**
  - Cập nhật `Errify.Api/Program.cs`: thêm `100.64.0.0/10` vào `KnownNetworks`, hỗ trợ `Database:DefaultMaxPoolSize`, `Database:DefaultCommandTimeoutSeconds`, `Database:SslMode`, và CORS allowlist tùy chọn `Cors:AllowedOrigins` (chỉ bật khi cấu hình, cấm wildcard `*` kèm credentials).
  - Thêm `JwtOptions.CookieDomain` tùy chọn (mặc định rỗng) và truyền vào `AuthCookieHelper` từ `AuthEndpoints.cs` (`LoginAsync`, `RefreshAsync`, `LogoutAsync`).
  - Cập nhật `.dockerignore` loại bỏ `artifacts/`, `tests/`, `infra/cloudflare-worker/node_modules/`, `infra/cloudflare-worker/.wrangler/`.
- **Cloudflare Worker Entrypoint & Tài liệu Migrate (`infra/cloudflare-worker/`):**
  - Tạo `package.json`, `tsconfig.json`, `wrangler.toml` (dùng native Durable Object Container API, không dùng gói deprecated `@cloudflare/containers`), `src/index.ts` (`ErrifyApiContainer`, `ErrifyWebContainer`, `ApiGateway` qua `interceptOutboundHttp("api.internal")`, `scheduled` keep-alive tùy chọn, bảo toàn WebSocket `/_blazor` & `/hubs/notifications`, SSE streaming không buffer, nhiều header `Set-Cookie`, ghi đè `X-Forwarded-For` từ `CF-Connecting-IP`, chặn `/metrics`, CORS allowlist và security headers tương đương Traefik).
  - Tạo `infra/cloudflare-worker/MIGRATION.md` hướng dẫn restore `postgres.sql.gz`, đồng bộ `errify_dictation_audio.tar.gz` & `errify_web_dataprotection.tar.gz` lên R2, xử lý `redis_dump.rdb`, nạp secret qua `wrangler secret put`, lưu ý Hyperdrive & Docker Buildx, smoke test và rollback.
- **Kiểm thử Unit (Strict TDD — Red trước Green):**
  - Thêm `R2DictationAudioStorageTests.cs`, `RedisConnectionStringParserTests.cs`, `PostgresConnectionStringDefaultsUriTests.cs`, `R2XmlRepositoryTests.cs`.

### Verification Status
- **Docker (`mcr.microsoft.com/dotnet/sdk:8.0`):**
  - TDD Red Evidence: xác nhận lỗi biên dịch do thiếu `Caching`, `Amazon`, `Security`, `R2DataProtectionOptions` trước khi viết mã sản xuất.
  - `dotnet build Errify.sln --no-restore --nologo`: **Thành công (0 Warning, 0 Error)**.
  - `dotnet format Errify.sln --no-restore --verify-no-changes`: **Đạt (0 lỗi định dạng)**.
  - `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-restore --filter Category=Unit --nologo`: **442/442 đạt (0 failed, 0 skipped)** (gồm `CleanArchitectureTests`, `DeterminismTests`, `WebInv01GuardrailTests` và 17 unit test mới).
  - `docker build -f src/Host/Errify.Api/Dockerfile` & `src/Host/Errify.Web/Dockerfile`: **Cả hai build Release thành công**.
- **Cloudflare Worker (`infra/cloudflare-worker/`):**
  - `npm run typecheck` (`tsc --noEmit`): **Đạt (0 lỗi TypeScript)**.
  - `npm run dry-run:worker` (`wrangler deploy --dry-run --containers-rollout=none`): **Đạt** (13.06 KiB / gzip 3.95 KiB, xác nhận đủ bindings `API_CONTAINER`, `WEB_CONTAINER` và toàn bộ `[vars]`).
  - Lưu ý môi trường: host thiếu plugin `docker-buildx` nên lệnh `wrangler deploy --dry-run` mặc định dừng ở bước `docker build --load` (đã ghi chú rõ trong `MIGRATION.md`).

## [Fix - Learner Feedback Batch 2 (Card Practice, Highlights, Review Level, Seed Quality, Reflex, SRS, Home Checklist)] - 2026-12-28

### Added & Changed
- **Chống trùng lặp câu hỏi & loại trừ câu vừa làm (#1):**
  - Cải tiến `QuestionBankGateway.BuildTemplateSignature()` để gom đúng các câu cùng mẫu chỉ khác chủ ngữ khi phần sau `___` ngắn (`< 16` ký tự).
  - Bổ sung `SelectDiversePrompts()` ưu tiên chọn câu vừa khác mẫu câu vừa khác đáp án đúng trước khi nới lỏng sang khác mẫu câu rồi mới `overflow`.
  - Bổ sung `IQuestionBankGateway.GetRandomQuestionsAsync(count, contentLevel, excludeQuestionIds)` và `ILearningSessionRepository.GetRecentQuestionIdsAsync(userId, maxQuestions: 50)` để `StartSessionCommandHandler` né câu vừa làm ở 6 phiên gần nhất (soft exclusion, tự bù đủ câu nếu pool nhỏ).
- **Hiển thị XP ở tổng kết luyện tập theo thẻ (#2):**
  - Gỡ bỏ điều kiện ẩn pill `+X XP` cho phiên `CardPractice` trong `Practice.razor` và cập nhật dòng mô tả làm rõ cộng XP nhưng không tăng số lượng thẻ.
- **Khoảng trắng quanh từ được nhấn mạnh trong giải thích & tổng kết (#3):**
  - Cập nhật `HighlightedExplanation.razor.css` (thêm `display: inline`, `box-decoration-break: clone`, `margin: 0 0.14rem`, cân chỉnh `padding: 0.06rem 0.28rem`) để chip màu không dính sát chữ liền kề.
  - Bổ sung kiểm tra phòng vệ khoảng trắng quanh placeholder trong `ExplanationHighlightRenderer.cs` (không tạo khoảng trắng thừa cạnh dấu câu hay trong trích dẫn).
  - Tách rõ khoảng trắng ở dòng điểm tổng kết `Practice.razor` (`data-testid="summary-score-text"`).
- **Ôn tập hôm nay mặc định & ghi nhớ trình độ (#4):**
  - `Review.razor` đọc `localStorage["errify.review.lastLevel"]`, fallback sang `localStorage["errify.practice.lastLevel"]`, lưu giá trị `ALL` khi chủ động chọn `"Tất cả trình độ"`, bổ sung lựa chọn `C2`, và hiển thị nhãn `"Đang ôn theo {level} — đổi trình độ"` cạnh nút tạo hàng đợi.
  - `Home.razor` truyền trình độ đã lưu vào `GenerateDailyReviewAsync(12, contentLevel: preferredLevel)` khi khởi tạo hàng đợi từ Tổng quan.
  - Cập nhật allowlist `localStorage` cho `Components/Pages/Review.razor` và `Components/Pages/Home.razor` trong `WebInv01GuardrailTests.cs`.
- **Sửa giải thích hiện tại đơn gây hiểu lầm với `"within twenty-four hours"` (#5):**
  - Cập nhật `SubjectVerbRecipes.cs`, tái sinh `THIRD_PERSON_S_MISSING.json` (10 câu B1) nêu rõ hiện tại đơn dùng vì chính sách/quy trình thường lệ và `"within twenty-four hours"` chỉ là thời hạn xử lý, không phải dấu hiệu thời gian của hiện tại đơn.
  - Bổ sung `ReflexSignalSeeder.NormalizeMisleadingPresentSimpleExplanationsAsync()` chuẩn hóa idempotent các bản ghi đã tồn tại trong DB lúc khởi động API.
- **Loại bỏ `"yet"` khỏi phương án sai của câu `Although / Even though / Though / Whereas` (#6):**
  - Cập nhật `ClausesPassiveRecipes.cs` (16 mẫu câu từ A1–C2) và tái sinh `ALTHOUGH_BUT_DOUBLE_CONJUNCTION.json` thay `"yet {S}"` bằng `"however {S}"` (A1–A2) hoặc `"so {S}"` (B1–C2).
  - Bổ sung rule `P-DBL_CONJ` trong `SampleQuestionSeedValidator.cs` chặn distractor `"yet"` / `"yet ..."`.
  - Bổ sung `Question.ReplaceYetDistractorInConcessiveClause()` và `ReflexSignalSeeder.NormalizeDoubleConjunctionYetDistractorsAsync()` chuẩn hóa idempotent câu đã có trong DB lúc khởi động API (gồm cả phương án ngắn `"yet"`).
- **Tách thông báo câu trước ở Phản xạ nhanh (#7):**
  - Di chuyển thông báo đúng của câu trước ra bên ngoài `.reflex-single-card` (`data-testid="reflex-prev-feedback"`), đổi nhãn rõ `"Câu trước chính xác — đáp án: {answer}"`, và xóa khi bắt đầu phiên mới / mở cấu hình / hoàn tất phiên.
- **Chống giãn lịch SRS 2 lần và hiển thị rõ ngày hẹn trên nút (#8):**
  - Thêm `CardReviewScheduleHelper.cs` tính khoảng ngày và định dạng ngày hẹn theo múi giờ Việt Nam (`UTC+7`).
  - `CardDetail.razor` hiển thị rõ khoảng + ngày `dd/MM` trên nút đánh giá; sau khi đã đánh giá (`!IsDue && NextReviewAtUtc.HasValue`) tự ẩn 2 nút chính và hiện lịch đã hẹn kèm nút phụ `"Đánh giá lại"`.
  - `Practice.razor` nạp `_sourceCard` khi luyện theo thẻ: nếu đã được đánh giá thì tổng kết chỉ hiện lịch đã hẹn kèm nút `"Đổi đánh giá"`, nếu chưa thì hiện nút có rõ khoảng và ngày `dd/MM`.
- **Dịch mã `TENSE_FORM_ERROR` & bỏ lặp 3 dòng mã lỗi (#9):**
  - Bổ sung từ điển nhãn hiển thị trong `GetMyErrorAnalysisQueryHandler` dịch `TENSE_FORM_ERROR` → `"Dùng sai dạng động từ theo thì"` / `"Incorrect Verb Tense Form"` (giữ nguyên 38 mẫu `StarterTaxonomyV1` và parity với `SampleQuestionSeedCatalog`).
  - `Home.razor` và `Profile.razor` tránh in trùng mã gốc/tiếng Việt/tiếng Anh khi chưa có bản dịch; `Review.razor` hiển thị tên tiếng Việt của mẫu lỗi trên từng câu ôn tập.
- **Checklist `"Hôm nay"` trên Tổng quan & gợi ý bước tiếp theo (#10):**
  - Thêm `ILearningSessionRepository.GetTodayPracticeStatsAsync()`, `GetTodayPracticeSummaryQuery`, endpoint `GET /api/v1/learning/sessions/today-summary`, `TodayPracticeSummaryViewModel` và `IErrifyApiClient.GetTodayPracticeSummaryAsync()`.
  - `Home.razor` hiển thị thẻ checklist `"Hôm nay"` (3 mục: Ôn tập hôm nay `x/target`, Luyện tập `số câu · +XP`, Thẻ đến hạn `số thẻ còn lại`) tự tick và hiện banner `"Hoàn thành hôm nay, chuỗi N ngày"` khi đủ `3/3`.
  - Đổi nút hành động chính ở hero theo việc chưa làm ưu tiên cao nhất (Ôn tập → Luyện tập → `Ôn N thẻ` → `Đã đủ hôm nay — hẹn mai`).

### Verification Status
- **Docker (`mcr.microsoft.com/dotnet/sdk:8.0`):**
  - `dotnet run --project tools/Errify.SampleSeedGenerator/Errify.SampleSeedGenerator.csproj --no-restore -- --out src/Modules/QuestionBank/Errify.QuestionBank.Infrastructure/Seed/SampleQuestions/v1`: **VALIDATED OK: 11400 questions across 38 patterns x 6 levels** (đã áp dụng rule mới chặn `"yet"`).
  - `dotnet build Errify.sln --nologo`: **Thành công (0 Warning, 0 Error)**.
  - `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-restore --filter Category!=Integration --nologo`: **422/422 đạt (0 failed, 0 skipped)** (gồm toàn bộ unit test, bUnit test mới và cũ, architecture test, determinism test, `WebInv01GuardrailTests` và `SampleQuestionSeedTests`).
  - Lưu ý: Integration test (Testcontainers) và Playwright E2E test cần Docker socket/Chromium nên sẽ kiểm chứng tiếp trên CI khi mở PR.

## [Feat - UX Feedback Improvements (Review, Practice TTS, Spelling, Dictation, Reflex)] - 2026-12-22

### Added & Changed
- **Đồng bộ hoàn thành Ôn tập hôm nay (`/review` & `/`):**
  - `Home.razor` gọi thêm `ApiClient.GetTodayDailyReviewAsync()` khi tải Tổng quan, hiển thị trạng thái hoàn thành (`✓ Đã ôn xong x/y`) hoặc tiếp tục (`Tiếp tục ôn tập (x/y)`), đồng thời đổi nhãn thẻ thành **Thẻ ghi nhớ SRS đến hạn** và ghi rõ đây là hàng đợi riêng với **Hàng đợi ôn tập hôm nay**.
  - Cập nhật lời gợi ý trong khối Lộ trình 5 phút khi người học đã ôn xong hôm nay.
  - `Review.razor` nâng cấp banner hoàn thành: nêu rõ ghi chú XP (phiên ôn lỗi sai không cộng thêm XP) và bổ sung các nút bước tiếp theo (**Luyện tập phiên mới**, **Lộ trình 5 phút Gia sư AI**, **Nghe & Chép 5 đoạn**, **Về Tổng quan**).
- **TTS Luyện tập & Ôn tập không lộ đáp án (`TtsPlayer.razor`, `Practice.razor`, `Review.razor`):**
  - Thêm parameter tùy chọn `BlankSpeechReplacement` vào `TtsPlayer.razor` để khi chưa chấm đáp án, khoảng trống `___` được đọc thành `, blank, ` thay vì bị xóa mất khiến giọng TTS tự lấp từ.
  - Sau khi người học đã kiểm tra đáp án, `Practice.razor` và `Review.razor` điền đáp án đúng vào chỗ trống để phát trọn câu hoàn chỉnh.
- **Sửa lỗi chính tả `business`:**
  - Sửa `'u-s-i-n-e-s-s'` thành `'b-u-s-i-n-e-s-s'` trong `CollocationMechanicsRecipes.cs` (dòng 196) và toàn bộ 10 bản ghi trong `SPELLING_ERROR.json`.
- **Nâng cấp Nghe & Chép (`/dictation`) với nhớ chỗ học, phiên ngắn & XP:**
  - Backend: thêm `EarnedXp` vào `DictationEvaluationResultDto`; `SubmitDictationAttemptCommandHandler` tính thưởng `+5 XP` chỉ khi người dùng **lần đầu tiên** đạt `≥ 90%` trên một đoạn (chống cày XP lặp lại); `DictationEndpoints.cs` gọi `IGamificationXpGateway.AwardXpAndTouchStreakAsync` khi `EarnedXp > 0`.
  - Frontend (`Dictation.razor`, `Dictation.razor.css`): lưu và khôi phục bộ bài/đoạn đang dở (`errify.dictation.lastProgress`) kèm fallback theo trình độ `errify.practice.lastLevel`; thêm chế độ phiên ngắn (`5 đoạn`, `10 đoạn`, `Tự do`) với thanh tiến độ; bổ sung thẻ tổng kết cuối phiên (độ chính xác TB, số đoạn 100%, XP nhận được, danh sách từ nghe sót/sai) và nút **Làm thêm 5 đoạn**.
  - Cập nhật danh sách trắng `localStorage` trong `WebInv01GuardrailTests.cs` cho `Components/Pages/Dictation.razor` (chỉ lưu tiến độ học không nhạy cảm).
- **Phản xạ nhanh (`/reflex`) chấp nhận đáp án đúng ngữ pháp khác & gợi ý ngữ cảnh:**
  - Mở rộng `ReflexQuestion.GetAcceptedAnswers()` cho các mốc thời gian mơ hồ: `PresentContinuous` với `this afternoon`/`tonight`/`tomorrow`/`next ...` chấp nhận thêm `will + V`; với `today` chấp nhận thêm `will + V` và quá khứ đơn; `FuturePerfect` với `by ...` (không có `already`/`for `) chấp nhận thêm `will + V`.
  - `ReflexTrainer.razor` hiển thị thêm gợi ý ngữ cảnh ngắn cạnh dấu hiệu cho các mốc thời gian mơ hồ.

### Verification Status
- **Docker (WSL, `mcr.microsoft.com/dotnet/sdk:8.0`):**
  - `dotnet restore Errify.sln && dotnet build Errify.sln --configuration Release --no-restore`: **Thành công (0 Warning, 0 Error)**.
  - `dotnet test tests/Errify.Tests/Errify.Tests.csproj --configuration Release --no-build --filter 'FullyQualifiedName~ReflexQuestionTests|FullyQualifiedName~ReviewBunitTests|FullyQualifiedName~TtsPlayerBunitTests|FullyQualifiedName~DictationBunitTests|FullyQualifiedName~AiAudioTtsTests|FullyQualifiedName~WebInv01GuardrailTests|FullyQualifiedName~DonationUiBunitTests'`: **45/45 đạt (0 failed, 0 skipped)**.

## [Fix - Resolve Release Build Errors and Unit Test Failures] - 2026-12-19

### Fixed
- **Errify.Web (`src/Host/Errify.Web/Components/Pages/Practice.razor`):** Xóa dòng gán thừa `_cardPracticeAutoStarted = false;` trong `ResetToSetup()` (lỗi `CS0103`) sau khi cơ chế tự động bắt đầu luyện tập theo thẻ đã được gỡ bỏ ở PR #61.
- **Errify.Api (`src/Host/Errify.Api/Endpoints/TutorEndpoints.cs`):** Sửa `result.NewlyCompleted` thành `result.NewlyCompletedToday` (lỗi `CS1061`) cho khớp với định nghĩa `DailyFiveMinuteCompleteResultDto` trong `ITutorWorkspaceService.cs`.
- **Errify.Web (`src/Host/Errify.Web/Components/Pages/CardDetail.razor`):**
  - Chuyển biểu thức `switch` dùng toán tử quan hệ `< 1` / `< 7` trong `GetNextRememberedIntervalLabel()` sang `if/else if` để tránh trình phân tích Razor nhận nhầm thành thẻ HTML mở.
  - Tiêm `TimeProvider` và thay `DateTimeOffset.UtcNow` trong `FormatNextReviewLabel()` bằng `TimeProvider.GetUtcNow()` để tuân thủ INV-10 (`DeterminismTests`).
- **Errify.Web (`src/Host/Errify.Web/Components/Pages/MyCards.razor`):** Tiêm `TimeProvider` và thay `DateTimeOffset.UtcNow` trong `FormatNextReviewLabel()` bằng `TimeProvider.GetUtcNow()` để tuân thủ INV-10 (`DeterminismTests`).
- **Errify.Tests (`DonationUiBunitTests.cs`, `SidebarAndProfileBunitTests.cs`, `WebInv01GuardrailTests.cs`):**
  - Giả lập `GetMyCardsAsync()` trong `DonationUiBunitTests.cs` để không gây `NullReferenceException` khi render `Home`.
  - Đăng ký `TimeProvider.System` cho `TestContext` trong `SidebarAndProfileBunitTests.cs`.
  - Thêm danh sách trắng rõ ràng trong `WebInv01GuardrailTests.cs` cho 3 tệp chỉ lưu tùy chọn giao diện không nhạy cảm trong `localStorage` (`Components/App.razor`, `wwwroot/js/themeToggle.js`, `Components/Pages/Practice.razor`); vẫn cấm mọi `sessionStorage` và mọi tệp khác dùng `localStorage`.

- **Errify.Tests.E2E (`tests/Errify.Tests.E2E/GoldenPathJourneyTests.cs`):** Đồng bộ các selector và chuỗi kiểm tra theo giao diện Warm Editorial Study Desk mới trên `Home.razor` (`section.landing-hero` → `section.landing-layout`, `.stats-grid` → `.metrics-strip`, `.stat-value` → `.metric-value`, `ngày liên tiếp` → `ngày`).

### Verification Status
- **Docker (WSL, `mcr.microsoft.com/dotnet/sdk:8.0`):**
  - `dotnet build Errify.sln --configuration Release --no-restore`: **Thành công (0 Warning, 0 Error)**.
  - `dotnet build tests/Errify.Tests.E2E/Errify.Tests.E2E.csproj --configuration Release --no-restore`: **Thành công (0 Warning, 0 Error)**.
  - `dotnet test tests/Errify.Tests/Errify.Tests.csproj --configuration Release --no-build --filter 'FullyQualifiedName!~Integration'`: **348/349 đạt** (chỉ lỗi thiếu `TimeProvider` trong `SidebarAndProfileBunitTests`), sau khi đăng ký `TimeProvider.System` đã chạy lại `SidebarAndProfileBunitTests`: **9/9 đạt**.
  - Lưu ý: Integration test và Playwright E2E test cần Docker socket/Chromium nên sẽ kiểm chứng trực tiếp trên GitHub Actions CI khi cập nhật PR.

## [Feat - Warm Editorial Study Desk UI/UX Redesign] - 2026-12-19

### Changed (Thiết kế lại toàn diện giao diện người học)
- **Design System & Typography (`wwwroot/app.css`, `Components/App.razor`, `wwwroot/js/themeToggle.js`):**
  - Loại bỏ hoàn toàn phong cách Indigo Glassmorphism (4 lớp `radial-gradient` mesh tím/xanh, `backdrop-filter: blur(...)`, gradient glow shadow trên nút bấm).
  - Áp dụng hệ thiết kế **Warm Editorial Study Desk**: nền giấy kem nhạt (`#F6F5F0`), bề mặt phẳng viền mảnh (`#FFFFFF` / `1px solid #E5E2D9`), màu nhấn thương hiệu **Forest Teal** (`#0F6B5B`) và mực than (`#1C1B18`).
  - Bổ sung bộ màu Dark Mode **Warm Slate** (`[data-theme="dark"]`) cùng nút chuyển đổi sáng/tối trên topbar, lưu `localStorage` (`errify-theme`) và inline script chống FOUC.
  - Nạp font `Be Vietnam Pro` (hỗ trợ đầy đủ dấu tiếng Việt) và `JetBrains Mono` (cho mã lỗi ngữ pháp, phím tắt `errify-kbd` và số liệu `tabular-nums`).
- **App Shell & Điều hướng (`MainLayout.razor`, `MainLayout.razor.css`, `NavMenu.razor`, `NavMenu.razor.css`):**
  - Thay logo ô vuông gradient `"E"` bằng SVG monogram đơn sắc biểu trưng cho việc sửa lỗi thành câu đúng.
  - Thêm nút toggle thu gọn/mở rộng sidebar rõ ràng trên desktop, bỏ hành vi click khoảng trống bất kỳ gây thu gọn ngoài ý muốn.
  - Phân nhóm menu điều hướng thành 3 khu vực rõ nghĩa: **Học hôm nay**, **Kỹ năng**, **Cộng đồng** (đưa **Ủng hộ Errify** về footer gọn gàng).
- **Trang chủ (`Home.razor`, `Home.razor.css`):**
  - Người dùng đã đăng nhập: thay 2 thẻ XP/Streak kính mờ rời rạc bằng **dải chỉ số ngang 4 cột** (XP & Cấp độ, Chuỗi ngày học, Thẻ đến hạn ôn, Mẫu lỗi đã ghi nhận), khối **Lộ trình 5 phút** viền trái nhấn Forest Teal và danh sách **Top lỗi sai** dạng dòng bảng phẳng có thanh tần suất sai tương đối.
  - Khách chưa đăng nhập (Landing): bố cục 2 cột kèm **thẻ chữa bài mẫu trực quan** (`She don't...` → `She doesn't...`).
- **Đồng bộ các trang học tập, Shared, Auth, Community & Admin (27 tệp `.razor.css`):**
  - Gỡ bỏ 100% `backdrop-filter`, `linear-gradient` và mã màu Indigo hardcoded trong toàn bộ `src/Host/Errify.Web/`, bao gồm `Practice`, `Review`, `MyCards`, `CardDetail`, `ReflexTrainer`, `Tutor`, `AiTutorChat`, `HighlightedExplanation`, `UserAccountMenu`, `UserSearchBar`, `NotificationBell`, `CardUnlockModal`, `AuthPromptModal`, `DonationModal`, `PasswordField`, `AccountSettings`, `Profile`, `Leaderboard`, `Contribute`, `Donate`, `Feedback`, `ForgotPassword`, `ResetPassword`, `Admin`, `AdminAuthSettingsSection`.

### Verification Status (Trạng thái kiểm chứng)
- Đã quét toàn bộ 48 tệp CSS trong `src/Host/Errify.Web/` (không tính `bootstrap/`): **0** dòng còn `backdrop-filter`, `radial-gradient`, `linear-gradient` hay mã màu Indigo cũ; **48/48** tệp CSS cân bằng ngoặc `{}` hợp lệ.
- **Chưa thể chạy `dotnet build` / `dotnet test` trên máy host** do môi trường hiện tại không cài .NET SDK (chỉ có `dotnet.exe` runtime) và không có Docker CLI. Cần chạy build/test trong CI hoặc môi trường có .NET 8 SDK / Docker (`mcr.microsoft.com/dotnet/sdk:8.0`) trước khi merge.

## [Feat - Tutor 5-Min XP Persistence, Card Practice Level Selection & Card Spaced Repetition] - 2026-12-19

### Fixed & Added (Xử lý 3 phản hồi người học mới nhất)
- **Cộng thật +50 XP khi hoàn thành Lộ trình 5 phút (`/tutor` & `/`):**
  - Thêm gateway `IGamificationXpGateway` (`Errify.Gamification.Contracts`) và implementation `GamificationXpGateway` (`Errify.Gamification.Infrastructure`) để cộng XP và cập nhật chuỗi học (Streak) vào `GamificationProfile`.
  - Đăng ký `IGamificationXpGateway` trong `Errify.Gamification.Infrastructure/DependencyInjection.cs` và gọi trong `TutorEndpoints.CompleteDailyPlanAsync` khi `result.NewlyCompleted && result.AwardedXp > 0`.
  - Tổng XP trên trang Tổng quan (`/`) sẽ tăng chính xác (ví dụ 550 → 600 XP) sau khi hoàn thành phiên 5 phút hôm nay.
- **Luyện tập theo thẻ tôn trọng trình độ CEFR & bỏ tự động chạy (`StartSessionCommand`, `Practice.razor`):**
  - Cập nhật `StartSessionCommandHandler`: khi có `ErrorPatternCode` kèm `ContentLevel`, ưu tiên lấy đúng câu thuộc trình độ đã chọn và chỉ bù từ các trình độ CEFR lân cận gần nhất nếu thiếu câu (không nhảy thẳng từ B1 lên C1/A1).
  - Mở rộng `IErrifyApiClient.StartCardPracticeSessionAsync` / `ErrifyApiClient.StartCardPracticeSessionAsync` nhận `contentLevel`.
  - Cập nhật `Practice.razor`: không tự động tạo phiên khi mở `/practice?cardId=...&pattern=...`; hiển thị màn hình chọn số câu và trình độ CEFR (tự nhớ và khôi phục trình độ lần gần nhất qua `localStorage` `errify.practice.lastLevel` hoặc `?level=`).
  - Cho phép cả người dùng khách chọn trình độ CEFR khi luyện tập theo nội dung thẻ.
- **Hàng đợi thẻ đến hạn ôn & lặp lại ngắt quãng (SRS) cho Các thẻ của tôi (`/`, `/cards`, `/cards/{id}`, `/practice`):**
  - Mở rộng entity `UserCard` (`Errify.Gamification.Domain`) với `NextReviewAtUtc`, `ReviewIntervalDays`, `ReviewCount`, `LastReviewedAtUtc`, `LastRemembered` cùng `RecordReview(bool remembered, DateTimeOffset now)` (lịch giãn dần 1 → 3 → 7 → 14 → 28 → 30 ngày khi nhớ; hẹn ngày mai khi chưa nhớ) và `IsDueForReview`.
  - Cập nhật `GamificationDbContext`, `GamificationDbContextModelSnapshot` và thêm migration `20261219000001_AddUserCardSpacedRepetition`.
  - Mở rộng `CardModels`, `GetMyCardsQuery` (kèm `DueCount`), `GetCardDetailQuery`; thêm `ReviewUserCardCommand` và endpoint `POST /api/v1/gamification/me/cards/{cardId:guid}/review`.
  - Cập nhật UI:
    - `Home.razor`: hiển thị số thẻ đến hạn ôn kèm liên kết nhanh đến `/cards`.
    - `MyCards.razor`: thêm hàng đợi **Đến hạn ôn hôm nay** ở đầu trang, bộ lọc **Đến hạn**, và nhãn **Ôn lại: hôm nay / ngày mai / dd/MM** trên từng thẻ kiến thức đã sở hữu.
    - `CardDetail.razor`: thêm nút lật ẩn/hiện kiến thức để tự kiểm tra, hai nút **Chưa nhớ (ngày mai)** và **Đã nhớ (+1/3/7 ngày)** kèm lịch ôn hiện tại.
    - `Practice.razor`: sau khi hoàn tất phiên luyện theo thẻ, gợi ý đánh dấu dựa trên độ chính xác (≥ 80% gợi ý Đã nhớ, ngược lại Chưa nhớ) và chờ người học xác nhận.

### Verification Status (Trạng thái kiểm chứng)
- Đã rà soát tĩnh toàn bộ tệp thay đổi, `_Imports.razor`, chữ ký DTO/handler và `git diff`.
- **Chưa thể chạy `dotnet build` / `dotnet test` trên máy host** do môi trường hiện tại không có .NET SDK (chỉ có `dotnet.exe` runtime không kèm SDK tại `C:\Program Files\dotnet\sdk`) và không có Docker. Cần chạy kiểm chứng build + test trong môi trường có .NET 8 SDK hoặc Docker (`mcr.microsoft.com/dotnet/sdk:8.0`) trước khi merge.

## [Feat - Persistent AI Tutor Hub, Daily 5-Minute Personalized Plan, Study Cards & Streak Reminder] - 2026-12-17

### Added (Gia sư AI thường trực + Lộ trình 5 phút cá nhân hóa + Thẻ ghi nhớ SRS + Nhắc giữ chuỗi)
- **Lưu lịch sử hội thoại, thẻ học cá nhân SRS & cài đặt nhắc giờ học (`Errify.AIIntegration.Domain`, `Errify.AIIntegration.Infrastructure`):**
  - Thêm các entity `TutorConversation`, `TutorMessage`, `UserStudyCard` (lịch ôn SRS tăng dần 1 -> 3 -> 7 -> 14 -> 30 ngày) và `UserTutorReminderPreference` (lưu giờ nhắc `HH:mm`, múi giờ và số ngày hoàn thành phiên 5 phút).
  - Thêm EF Core migration `20261217000002_AddTutorConversationsStudyCardsAndReminders` trên schema `ai_integration`.
  - Thêm `ITutorWorkspaceService` và `TutorWorkspaceService`: quản lý CRUD hội thoại, lưu/ôn thẻ học cá nhân, tổng hợp lộ trình **5 phút hôm nay** (3 câu luyện tập theo lỗi sai gần nhất + 1 câu nghe/TTS + số thẻ đến hạn), nút **Cho mình câu nữa**, chấm câu luyện tập (tuân thủ INV-01) và ghi nhận hoàn thành (+50 XP, hẹn ngày mai).
  - Mở rộng `StreamTutorChatQuery` hỗ trợ chế độ hỏi đáp tự do (`QuestionId == Guid.Empty`) và `TutorEndpoints` tự động nạp/lưu hội thoại khi có `ConversationId`, cùng đầy đủ endpoint cho `/conversations`, `/study-cards`, `/reminder`, `/daily-plan/*`.
- **Giao diện Gia sư AI thường trực & Lộ trình 5 phút (`Errify.Web`):**
  - Thêm mục **Gia sư AI** (`/tutor`) vào thanh điều hướng `NavMenu.razor`.
  - Thêm thẻ nổi bật **5 phút hôm nay với Gia sư** trên trang chủ `Home.razor` dẫn thẳng vào phiên 5 phút hoặc hộp chat Gia sư AI.
  - Tạo trang `Tutor.razor` & `Tutor.razor.css` gồm 3 tab: **5 phút hôm nay** (3 câu trắc nghiệm + 1 câu nghe/TTS, nút **Cho mình câu nữa**, **Lưu thành thẻ**, hoàn thành nhận XP và chọn giờ nhắc giữ chuỗi), **Trò chuyện** (sidebar lịch sử hội thoại lưu theo tài khoản), và **Thẻ đã lưu** (ôn tập SRS).
  - Bổ sung nút **Lưu thành thẻ** ngay trên mỗi phản hồi hoàn tất trong `AiTutorChat.razor`.
- **Unit Tests mới (`tests/Errify.Tests`):**
  - Thêm `TutorWorkspaceDomainTests.cs` và `TutorPageBunitTests.cs`.

### Verified (Kiểm chứng trong Docker `mcr.microsoft.com/dotnet/sdk:8.0`)
- **`docker run --rm -v /home/moma/Desktop/Duy/Errify:/src -w /src mcr.microsoft.com/dotnet/sdk:8.0 dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "Category=Unit" --blame-hang-timeout 30s --verbosity minimal`:** **406/406 Passed** (**0 Failed**, **0 Skipped**, build toàn bộ 49 project thành công).

## [Fix - Batch 1 Core Learner Feedback: Dictation, Review, TTS, AI Tutor, Question Casing & Reflex] - 2026-12-17

### Fixed (Khắc phục 8 nhóm lỗi cốt lõi theo phản hồi người học)
- **Nghe & Chép (`/dictation`) — Nút thử lại audio tại chỗ & giữ vị trí học qua URL query (`Errify.Web`):**
  - Cập nhật `src/Host/Errify.Web/wwwroot/js/dictationAudio.js` & `src/Host/Errify.Web/Components/Pages/Dictation.razor`: bổ sung nút **Thử lại audio** (`reloadAndPlay` kèm cache-bust) ngay khi lỗi tải audio xảy ra mà không mất bộ bài, đoạn hiện tại hay nội dung đã nhập; đồng bộ vô hiệu hóa nút chọn tốc độ khi lỗi audio; lưu và khôi phục vị trí bộ bài/đoạn học qua URL query `?pack=...&item=...` (tuân thủ hoàn toàn INV-01 không dùng `localStorage`).
- **Nghe & Chép (`/dictation`) — Chuẩn hóa số chữ số và chữ tiếng Anh khi chấm điểm (`Errify.Dictation.Application`):**
  - Thêm `EnglishNumberNormalizer` (`src/Modules/Dictation/Errify.Dictation.Application/Services/EnglishNumberNormalizer.cs`) và tích hợp vào `DictationDiffEvaluator`: chuẩn hóa tương đương số đếm (`"204"` ↔ `"two hundred four"` / `"two hundred and four"` / `"two oh four"`), số thứ tự (`"21st"` ↔ `"twenty-first"`), số năm/phòng ghép cặp (`"1998"` ↔ `"nineteen ninety-eight"`), số hàng nghìn (`"1,200"` ↔ `"one thousand two hundred"`) và số thập phân (`"3.5"` ↔ `"three point five"`).
- **Luyện tập B1 — Chuẩn hóa viết hoa phương án & giải thích khi chỗ trống nằm giữa câu (`Errify.QuestionBank` & `Errify.AIIntegration`):**
  - Thêm `OptionCasingNormalizer` (`src/Modules/QuestionBank/Errify.QuestionBank.Contracts/OptionCasingNormalizer.cs`), cập nhật `QuestionGenerationPromptBuilder`, `LlmQuestionJsonParser`, `Question.NormalizeOptionTexts` và bước idempotent cleanup trong `ReflexSignalSeeder` để hạ chữ hoa sai quy tắc giữa câu (như `"Is"` -> `"is"`) trong khi bảo toàn đầu câu, đại từ `"I"`/`"I'm"`, từ viết tắt và danh từ riêng.
- **Ôn tập hôm nay (`/review`) — Làm bài tương tác đầy đủ & lọc theo trình độ CEFR (`Errify.AdaptiveLearning`, `Errify.QuestionBank`, `Errify.Api`, `Errify.Web`):**
  - Mở rộng `IQuestionBankGateway.GetRandomQuestionsByPatternAsync` hỗ trợ lọc theo `contentLevel` (ưu tiên đúng CEFR, chỉ fallback sang trình độ lân cận gần nhất nếu thiếu câu).
  - Mở rộng `ReviewItem` và `DailyReviewQueue` lưu trạng thái trả lời (`SubmittedOptionId`, `IsCorrect`, `AnsweredAtUtc`), tự động gọi `MarkCompleted()` khi hoàn tất đủ câu; thêm EF migration `20261217000001_AddReviewItemAnswersAndLevel`.
  - Thêm command `SubmitDailyReviewAnswerCommand`, endpoint `POST /api/v1/adaptive-learning/daily-reviews/{queueId}/items/{itemId}/submit` và nâng cấp `Review.razor` thành giao diện làm bài tương tác (chọn trình độ CEFR, chọn phương án, kiểm tra đáp án, giải thích, nghe TTS, hỏi Gia sư AI, tổng kết hoàn thành).
- **TTS (`TtsPlayer`) — Khắc phục bấm lần đầu im lặng & hiển thị trạng thái đang chuẩn bị (`Errify.Web`):**
  - Cập nhật `src/Host/Errify.Web/wwwroot/js/tutorAudio.js` và `src/Host/Errify.Web/Components/Shared/TtsPlayer.razor`: bỏ ràng buộc `src` trực tiếp trên thẻ `<audio>` để loại bỏ race condition `AbortError` với Blazor DOM diff, tải âm thanh qua `fetch` -> `Blob URL` kèm LRU cache + `AbortController` + tự dừng các `<audio>` khác tránh chồng tiếng, thêm delay 40ms sau `speechSynthesis.cancel()` cho fallback Chromium, và hiển thị trạng thái `Đang chuẩn bị...` / spinner ngay từ lần bấm đầu.
- **Gia sư AI — Giữ ngữ cảnh hội thoại đa lượt, giảm mạnh độ trễ & ổn định stream SSE (`Errify.AIIntegration`, `Errify.Api`, `Errify.Web`):**
  - Mở rộng `IAiTutorStreamingClient`, `OpenAiTutorStreamingClient`, `DynamicAiTutorStreamingClient`, `MeteredAiTutorStreamingClient`, `StreamTutorChatQuery`, `TutorEndpoints` và `AiTutorChat.razor` để truyền lịch sử hội thoại gần nhất (tối đa 16 lượt) vào LLM, bổ sung chỉ dẫn hệ thống bám sát lượt hội thoại gần nhất.
  - Tối ưu độ trễ: chạy song song 3 truy vấn DB bằng `Task.WhenAll`, thêm `reasoning_effort = "low"` + cache capability trong `OpenAiChatRequestBuilder`, throttle render Blazor Server mỗi 70ms thay vì mỗi token, nâng timeout stream lên 90s (API) / 120s (Web), retry 1 lần lỗi transient, phát sự kiện `event: error` sạch kèm nút **Thử lại** trên UI.
- **Phản xạ nhanh (`/reflex`) — Vị trí trạng từ `always` & chấp nhận quá khứ đơn hợp lệ cho cụm `before ...` (`Errify.QuestionBank` & `Errify.ReflexSeedGenerator`):**
  - Thêm `ReflexVerbConjugator`, mở rộng `ReflexQuestion.GetAcceptedAnswers()`, `FormatPromptSentence()` và `NormalizeLegacyTemplate()`, cập nhật `QuestionBankGateway.EvaluateReflexAttemptAsync`, `ReflexSignalSeeder` (idempotent legacy cleanup trên DB cũ) và `ReflexSeedGeneratorEngine` (sửa dấu chấm đôi `since 9 a.m..`).

### Verified (Kiểm chứng trong Docker `mcr.microsoft.com/dotnet/sdk:8.0`)
- **`docker run --rm -v /home/moma/Desktop/Duy/Errify:/src -w /src mcr.microsoft.com/dotnet/sdk:8.0 dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "Category=Unit" --blame-hang-timeout 30s --verbosity minimal`:** **402/402 Passed** (**0 Failed**, **0 Skipped**, build toàn bộ 49 project thành công).

## [Fix - Admin TTS Blob Playback (CSP-Safe) & Strip Blank Placeholders] - 2026-12-15

### Fixed (Sửa lỗi không nghe được âm thanh TTS gói API trong Admin & bỏ ký tự `___` khi đọc)
- **Khắc phục trình phát TTS trong Admin bị CSP chặn `data:` URI & race condition `@ref` (`Errify.Web`):**
  - Cập nhật `src/Host/Errify.Web/wwwroot/js/tutorAudio.js`: bổ sung `loadBase64`, `replay`, `release` chuyển dữ liệu âm thanh base64 thành `Blob` + `URL.createObjectURL(blob)` (`blob:` URL tuân thủ hoàn toàn chính sách CSP `media-src 'self' blob:;` của Traefik mà không cần nới lỏng bảo mật), thu hồi `blob:` URL cũ bằng `URL.revokeObjectURL` khi nạp mới hoặc hủy component, đồng thời cập nhật `playDataUrl` dùng chung cơ chế `Blob`.
  - Cập nhật `src/Host/Errify.Web/Components/Admin/AdminAiSettingsSection.razor`: bỏ thuộc tính `src="data:..."` trên thẻ `<audio>`, nạp âm thanh trong `OnAfterRenderAsync` để đảm bảo `@ref` đã gắn vào DOM ngay từ lần kiểm thử đầu tiên, nút **Phát lại** gọi trực tiếp `errifyAudio.replay` (không gửi lại payload base64 qua SignalR), hiển thị cảnh báo rõ nếu trình duyệt chặn autoplay/lỗi phát, và gọi `errifyAudio.release` khi dispose.
  - Bật `enableRangeProcessing: true` cho endpoint TTS tại `src/Host/Errify.Web/Services/Audio/BffAudioEndpoints.cs` và `src/Host/Errify.Api/Endpoints/AudioEndpoints.cs` để hỗ trợ HTTP Range (tương thích tốt hơn trên Safari/iOS).
- **Lọc bỏ ký tự chỗ trống `___` trước khi đọc TTS (`Errify.AIIntegration.Application`, `Errify.Api` & `Errify.Web`):**
  - Thêm `TtsTextSanitizer` (`src/Modules/AIIntegration/Errify.AIIntegration.Application/Audio/TtsTextSanitizer.cs`) loại bỏ chuỗi chỗ trống dạng `___`, `[___]`, `(___)` (từ 2 dấu gạch dưới trở lên) và chuẩn hóa khoảng trắng thừa/dấu câu trước khi phát âm.
  - Tích hợp đồng bộ `TtsTextSanitizer` vào `SynthesizeSpeechQueryHandler`, `TestAiTtsCommandHandler`, `AudioEndpoints` (khớp ETag/cache key), `TtsPlayer.razor` và `tutorAudio.js` (`speakFallback` cho Web Speech API).
- **Bổ sung & cập nhật Unit Tests (`tests/Errify.Tests`):**
  - Cập nhật `tests/Errify.Tests/Unit/Web/AdminConsoleBunitTests.cs` kiểm chứng `<audio>` không gắn `src="data:..."`, gọi `errifyAudio.loadBase64` và `errifyAudio.replay`.
  - Bổ sung 10 test case trong `tests/Errify.Tests/Unit/AIIntegration/AiAudioTtsTests.cs` kiểm chứng `TtsTextSanitizer.SanitizeForSpeech` và `SynthesizeSpeechQueryHandler` với câu chứa `___`.

### Verified (Kiểm chứng trong Docker `mcr.microsoft.com/dotnet/sdk:8.0` & Node.js)
- **`docker run ... dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "FullyQualifiedName~AdminConsoleBunitTests|FullyQualifiedName~AiAudioTtsTests|FullyQualifiedName~OpenAiParameterCompatibilityTests"`:** **26/26 Passed** (**0 Failed**, **0 Skipped**, build toàn bộ 49 project thành công).
- **`node --check src/Host/Errify.Web/wwwroot/js/tutorAudio.js`:** Hợp lệ cú pháp (exit code 0).

## [Fix - AI Chat Parameter Compatibility, TTS Realtime Guidance & BFF Audio Reload] - 2026-12-15

### Fixed (Sửa lỗi cấu hình AI Engine, tương thích model OpenAI mới và phát âm thanh BFF)
- **Tương thích tham số `max_completion_tokens` & `temperature` cho toàn bộ client OpenAI Chat (`Errify.AIIntegration.Infrastructure`):**
  - Thêm `OpenAiChatRequestBuilder` (`src/Modules/AIIntegration/Errify.AIIntegration.Infrastructure/AI/OpenAiChatRequestBuilder.cs`) tự động dùng `max_completion_tokens` và lược bỏ `temperature` mặc định cho các model OpenAI thế hệ mới (`o1*`, `o3*`, `o4*`, `gpt-5*`, `gpt-6*`), đồng thời tự động retry chuyển đổi tham số (`max_tokens` ↔ `max_completion_tokens`, bỏ `temperature` hoặc `stream_options`) nếu provider trả HTTP 400 `Unsupported parameter` / `Unsupported value`.
  - Áp dụng đồng bộ cho `OpenAiProviderDiagnosticClient` (Kiểm tra kết nối & Playground), `OpenAiTutorStreamingClient` (Gia sư AI Streaming) và `OpenAiQuestionGenerator` (Sinh câu hỏi AI).
- **Cảnh báo & gợi ý TTS model chuẩn (`Errify.AIIntegration.Infrastructure` & `Errify.Web`):**
  - Bổ sung `OpenAiAudioGenerator.BuildTtsErrorHint(...)` dùng chung cho `OpenAiAudioGenerator` và `OpenAiProviderDiagnosticClient`: khi model TTS thuộc Realtime API (ví dụ `gpt-realtime-*`) trả lỗi từ `/audio/speech`, hiển thị rõ hướng dẫn chuyển sang model TTS chuẩn (`gpt-4o-mini-tts`, `tts-1`, `tts-1-hd`).
  - Cập nhật `AdminAiSettingsSection.razor` & `AdminAiSettingsSection.razor.css`: thêm `<datalist>` gợi ý TTS model chuẩn (`gpt-4o-mini-tts`, `tts-1`, `tts-1-hd`) và cảnh báo trực tiếp ngay khi nhập model Realtime.
- **Sửa lỗi phát lại BFF Audio (`Nghe qua BFF`) & UX form cấu hình AI (`Errify.Web`):**
  - Cập nhật `src/Host/Errify.Web/wwwroot/js/tutorAudio.js`: bắt buộc gọi `element.load()` khi thẻ `<audio>` đang ở trạng thái lỗi (`element.error !== null`), `NETWORK_NO_SOURCE` hoặc `readyState === 0` thay vì bỏ qua khi trùng `src`; bổ sung `probeAudioUrl(url)` để đọc mã HTTP và chi tiết lỗi ProblemDetails từ `/bff/audio/tts`.
  - Cập nhật `src/Host/Errify.Web/Components/Shared/TtsPlayer.razor`: thêm tham số `ShowDetailedError` (hiển thị mã HTTP & lý do cụ thể khi kiểm thử trên trang Admin, giữ nguyên fallback Web Speech API mượt cho học viên) và `CacheVersion` (chống cache trình duyệt cũ sau khi Admin lưu cấu hình AI mới).
  - Cập nhật `AdminAiSettingsSection.razor`: chống xung đột giữa nhập API Key mới và checkbox `Xóa API Key đang lưu trong cơ sở dữ liệu khi lưu`, cảnh báo rõ khi xóa key cùng lúc bật AI Thật, hiển thị banner thông báo khi có thay đổi chưa lưu và ghi rõ cấu hình đã lưu hiện hành mà nút `Nghe qua BFF` đang sử dụng.
- **Bổ sung Unit Test (`tests/Errify.Tests`):**
  - Thêm `tests/Errify.Tests/Unit/AIIntegration/OpenAiParameterCompatibilityTests.cs` (5 test case kiểm chứng `gpt-6-luna`, retry `max_tokens`/`temperature`, streaming retry, `gpt-5-mini` question generator và gợi ý lỗi Realtime TTS).

### Verified (Kiểm chứng trong Docker `mcr.microsoft.com/dotnet/sdk:8.0`)
- **`dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "Category=Unit" --verbosity minimal`:** **379/379 Passed** (**0 Failed**, **0 Skipped**, build toàn bộ 49 project thành công).

## [Feat - IP/Device Access Tracing & Multi-Session Management] - 2026-12-15

### Added (Truy vết truy cập IP/thiết bị và quản lý phiên đăng nhập đa thiết bị)
- **Tiện ích chuẩn hóa IP & phân tích thiết bị (`Errify.SharedKernel`):**
  - Thêm `ClientDeviceInfo` và `UserAgentParser` (`src/SharedKernel/Errify.SharedKernel/ClientMetadata/`) để chuẩn hóa địa chỉ IP (gồm loại bỏ tiền tố `::ffff:` và tách `X-Forwarded-For`) và phân tích nội bộ `User-Agent` thành Trình duyệt, Hệ điều hành và Loại thiết bị (`Desktop` / `Mobile` / `Tablet` / `Bot` / `Unknown`).
- **Quản lý phiên đăng nhập & thu hồi tức thì (`Errify.Identity` & `Errify.Api`):**
  - Thêm thực thể `UserSession` (`identity.identity_user_sessions`, migration `20261215000001_AddUserSessions`) lưu toàn bộ lịch sử phiên đăng nhập (đang hoạt động, đã đăng xuất/thu hồi, hết hạn) kèm IP đăng nhập, IP gần nhất, `User-Agent`, Trình duyệt, Hệ điều hành, Loại thiết bị, thời điểm tạo, hoạt động cuối và lý do thu hồi.
  - Cập nhật `LoginCommand`, `RefreshTokenCommand`, `LogoutCommand`, `ChangeMyPasswordCommand`, `ResetPasswordCommand`, `LockUserCommand` để đồng bộ vòng đời phiên và gắn claim `sid` (SessionId) vào JWT Access Token.
  - Bổ sung `ISessionValidationService` (`CachedSessionValidationService` dùng `IMemoryCache`) tích hợp vào `JwtBearerEvents.OnTokenValidated` trong `Errify.Api/Program.cs`, giúp thu hồi phiên mất hiệu lực ngay lập tức.
  - Thêm `GetUserSessionsQuery`, `RevokeSessionCommand`, `RevokeOtherSessionsCommand`, `RevokeAllUserSessionsCommand` cùng các endpoint `/api/v1/auth/sessions`, `/api/v1/auth/sessions/{sessionId}`, `/api/v1/auth/sessions/revoke-others`, và nhóm endpoint quản trị `/api/v1/admin/users/{id}/sessions*`.
  - Bổ sung `SessionRetentionService` tự động dọn lịch sử phiên đã hết hạn/thu hồi cũ hơn 90 ngày.
- **Truy vết truy cập IP & thông tin máy (`Errify.Analytics` & `Errify.Api`):**
  - Thêm thực thể `AccessTraceLog` (`analytics.access_trace_logs`, migration `20261215000001_AddAccessTraceLogs`) ghi nhận lượt truy cập của cả khách ẩn danh lẫn người dùng đã đăng nhập (IP, Trình duyệt, HĐH, Loại thiết bị, `UserId`/Email, đường dẫn trang, thời gian).
  - Bổ sung `GetAccessTracesQuery` và endpoint `GET /api/v1/admin/analytics/traces` hỗ trợ lọc theo từ khóa, IP, trạng thái đăng nhập, số ngày và phân trang; mở rộng `VisitorStatsRepository.PurgeBeforeAsync` dọn nhật ký truy vết sau 90 ngày.
- **Chuyển tiếp IP/User-Agent qua BFF & Giao diện Blazor (`Errify.Web`):**
  - Cập nhật `BffAuthEndpoints`, `AuthSessionRefreshMiddleware` và `VisitTrackingMiddleware` để chuyển tiếp `X-Forwarded-For`, `User-Agent`, đường dẫn và cookie xác thực về `Errify.Api`.
  - Mở rộng `IErrifyApiClient` / `ErrifyApiClient`, `AuthModels`, `AdminModels` với các API quản lý phiên và nhật ký truy vết.
  - Cập nhật `/account` (`AccountSettings.razor`): thêm mục **Phiên đăng nhập & Thiết bị** hiển thị phiên hiện tại, danh sách các phiên khác kèm IP/thiết bị, nút đăng xuất từng phiên và nút **Đăng xuất tất cả phiên khác** (giữ nguyên phiên hiện tại).
  - Cập nhật Admin Console: thêm bảng **Nhật ký truy vết truy cập (IP & Thiết bị)** có bộ lọc và phân trang trong `AdminTrafficSection.razor`, và thêm mục quản lý/cưỡng chế đăng xuất phiên của từng người dùng trong `UserEditorDrawer.razor`.

### Verified (Kiểm chứng trong Docker `mcr.microsoft.com/dotnet/sdk:8.0`)
- **`dotnet build Errify.sln -c Release`:** Thành công (**0 Warning(s)**, **0 Error(s)**).
- **`dotnet test tests/Errify.Tests/Errify.Tests.csproj -c Release --no-build --filter 'Category!=Integration'`:** **374/374 Passed** (**0 Failed**, **0 Skipped** — bao gồm 17 test case mới trong `UserSessionAndTrackingTests` và `AccessTraceTests`).

## [Fix - User Feedbacks: Dictation, Reflex Trainer & Admin Feedback] - 2026-12-15

### Fixed (Xử lý 4 góp ý người dùng và lỗi hiển thị form Góp ý trong Admin)
- **Nghe & Chép (`/dictation`) — UX trạng thái trống & startup seeder:**
  - Cập nhật `src/Host/Errify.Web/Components/Pages/Dictation.razor` và `Dictation.razor.css`: thay thông báo nhắc quản trị viên import ZIP bằng thông điệp thân thiện dành cho Học viên, kèm nút điều hướng nhanh tới `/reflex` và `/practice`.
  - Bổ sung `DictationStartupSeeder` (`Errify.Dictation.Infrastructure`) cùng cấu hình `DictationStorage:SeedZipPath`, tự động import và xuất bản bộ bài nghe mặc định khi khởi động API nếu bảng `dictation_packs` còn trống.
- **Tổng kết Phản xạ nhanh (`/reflex`) — Sửa độ chính xác `4/6` sau phiên 10 câu:**
  - Mở rộng `ReflexSessionSummaryDto` và `ReflexSessionSummaryViewModel` thêm `FirstAttemptCorrectCount` và `TotalMainQuestions` tính trên toàn bộ câu chính (không tính lượt ôn lại), giữ tương thích ngược với `MixedCorrectCount` / `MixedTotalCount`.
  - Cập nhật `ReflexTrainer.razor` hiển thị độ chính xác lần đầu trên toàn bộ câu chính kèm tỉ lệ phần trăm và chú thích rõ phạm vi tính.
- **Phản xạ nhanh — Chuẩn hóa ngữ pháp Quá khứ hoàn thành, bỏ `<...>`, vị trí trạng từ tự nhiên & dấu chấm cuối câu:**
  - Sửa `tools/Errify.ReflexSeedGenerator/Core/ReflexSeedGeneratorEngine.cs`: thay 4 dấu hiệu mơ hồ của `PastPerfect` (`before dinner yesterday` → `before we had dinner yesterday`, `before noon yesterday` → `by noon yesterday`, `before the deadline yesterday` → `before the deadline passed`, `before leaving yesterday` → `before the team left yesterday`); loại bỏ dấu hiệu gây nhập nhằng (`this morning` ở `PresentContinuous`, `just` cuối câu ở `PresentPerfect`); đặt trạng từ tần suất (`always`, `usually`, `often`) trước động từ `{0}`; bỏ hoàn toàn ngoặc nhọn `<...>` và kết thúc mọi câu bằng dấu chấm `.`.
  - Tái tạo toàn bộ 12 tệp `seeds/reflex/*.json` (12.000 câu) và cập nhật 16 câu mặc định trong `ReflexSignalSeeder.cs`.
  - Cập nhật `ReflexQuestion.FormatPromptSentence()` tự động làm sạch `<` `>` (với dữ liệu cũ trong DB) và đảm bảo kết thúc bằng dấu chấm câu.
  - Cập nhật `ReflexTrainer.razor` bỏ `&lt;` `&gt;` trên huy hiệu dấu hiệu, hiển thị `Dấu hiệu: <tag>`.
  - Nâng cấp `ImportAdminReflexQuestionsCommand` và `AdminReflexQuestionEndpoints` hỗ trợ tùy chọn `?overwrite=true` để cập nhật (upsert) các câu hỏi hiện có theo `ExternalKey` khi re-import JSON.
- **Trang Quản trị Góp ý — Sửa lỗi `Thành viên Errify ()` & đồng bộ form xử lý góp ý:**
  - Cập nhật `SubmitUserFeedbackCommandHandler` và `SearchAdminFeedbacksQueryHandler` (`Errify.UserProfile.Application`) tự động tra cứu `DisplayName` và `Email` qua `IIdentityEmailGateway` khi claim JWT thiếu thông tin (và tự động bổ sung cho cả các góp ý cũ đã lưu trong DB).
  - Cập nhật `FeedbackReviewDrawer.razor`: ẩn dấu ngoặc đơn rỗng `()` khi không có email, hiển thị thêm phân loại góp ý và reset `_loadedId` khi đóng drawer để luôn nạp đúng trạng thái & phản hồi mới nhất mỗi lần mở lại.

### Verified (Kiểm chứng trong Docker `mcr.microsoft.com/dotnet/sdk:8.0`)
- **`dotnet run --project tools/Errify.ReflexSeedGenerator -c Release -- --out seeds/reflex`:** Sinh và kiểm định thành công **12.000 câu / 12 thì**, không còn `<`, `>`, hay `before dinner yesterday`.
- **`dotnet build Errify.sln -c Release`:** Thành công (**0 Warning(s)**, **0 Error(s)**).
- **`dotnet test tests/Errify.Tests/Errify.Tests.csproj -c Release --no-build --filter 'Category!=Integration'`:** **357/357 Passed** (**0 Failed**, **0 Skipped** — bao gồm các unit test & bUnit test mới cho tổng kết 10 câu Phản xạ nhanh, `FormatPromptSentence`, `ReflexSignalSeeder`, `SubmitUserFeedbackCommandHandler`, `SearchAdminFeedbacksQueryHandler`, và `ReflexTrainer`).

## [Fix - Auth Integration Test Rate Limit Isolation] - 2026-12-07

### Fixed (Sửa lỗi HTTP 429 trong Integration Tests cho luồng Lockout & Auth E2E)
- **Cho phép cấu hình ngưỡng `RateLimiting:LoginPermitLimit` (`Errify.Api`):**
  - Cập nhật `src/Host/Errify.Api/Program.cs` để đọc `RateLimiting:LoginPermitLimit` từ `IConfiguration` (giá trị mặc định giữ nguyên `5` request/giây/IP như production).
- **Cô lập integration tests không kiểm thử rate limit (`Errify.Tests`):**
  - Bổ sung `RateLimiting:LoginPermitLimit = "100"` trong `WebApplicationFactory` của `AdminAiSettingsAndAuthMeTests` và `AuthAndUserProfileTests` để các kịch bản kiểm thử khóa tài khoản (`423 Locked`) và luồng E2E auth/profile không bị chặn bởi `429 Too Many Requests` khi chạy nối tiếp trên cùng `TestServer` (`RemoteIpAddress` là `null`).
  - `AuthLoginRateLimitingTests` giữ nguyên cấu hình mặc định để tiếp tục kiểm chứng ngưỡng `5 req/s/IP` và `10` request đồng thời toàn cục.
- **Đồng bộ 2 unit test theo hành vi bảo mật mới từ PR #49 (`Errify.Tests`):**
  - Cập nhật `DynamicAiSettingsTests.AesGcmAiSecretProtector_ShouldEncryptDecryptSafely_AndMaskWithoutLeakingSecret` kiểm tra tiền tố `"v2:"` khớp chuẩn HKDF-SHA256 hiện tại của `AesGcmAiSecretProtector`.
  - Cập nhật `AccountAndPasswordTests.ChangeMyPassword_ShouldValidateCurrentPasswordAndHashNewPassword` kiểm chứng `SaveChangesAsync` được gọi 1 lần khi ghi nhận sai mật khẩu hiện tại (`RecordFailedLogin`) và tổng 2 lần sau khi đổi mật khẩu thành công.

### Verified (Kiểm chứng trong Docker `mcr.microsoft.com/dotnet/sdk:8.0`)
- **`dotnet build Errify.sln --configuration Release --no-restore`:** Thành công (**0 Warning(s)**, **0 Error(s)**).
- **`dotnet format Errify.sln --verify-no-changes --no-restore`:** Đạt (**0 Error**).
- **`dotnet test tests/Errify.Tests/Errify.Tests.csproj --configuration Release --no-build`:** **365/365 Passed** (**0 Failed**, **0 Skipped** — toàn bộ Unit, Architecture và Integration tests).

## [Fix - OutboundUrlGuard IDE0011 Formatting] - 2026-12-06

### Fixed (Sửa lỗi định dạng code style `IDE0011`)
- **Bổ sung dấu ngoặc nhọn `{ }` cho câu lệnh `if` (`Errify.AIIntegration.Infrastructure`):**
  - Cập nhật `src/Modules/AIIntegration/Errify.AIIntegration.Infrastructure/Security/OutboundUrlGuard.cs` (các dòng kiểm tra dải IPv4 riêng tư/đặc biệt và IPv6 Unique Local `fc00::/7`) để tuân thủ quy tắc `IDE0011` trong `.editorconfig`.

### Verified (Kiểm chứng)
- **`dotnet format style Errify.sln --verify-no-changes --no-restore` & `dotnet format analyzers Errify.sln --verify-no-changes --no-restore` (`mcr.microsoft.com/dotnet/sdk:8.0` trong WSL Docker):** Đạt **0 Error**, không còn lỗi `IDE0011`.
- **`dotnet build Errify.sln --no-restore`:** Thành công (**0 Warning(s)**, **0 Error(s)**).
- **`dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build`:**
  - `OutboundUrlGuard` tests: **8/8 Passed**.
  - `CleanArchitectureTests`: **6/6 Passed**.

## [Perf - Global Auth Concurrency Limiter] - 2026-12-06

### Added & Changed (Bảo vệ CPU toàn hệ thống với Global Concurrency Limiter)
- **Giới hạn đồng thời toàn cục cho Auth (`Errify.Api`):**
  - Tạo metadata `AuthConcurrencyRateLimitMetadata` tại `src/Host/Errify.Api/Infrastructure/AuthConcurrencyRateLimitMetadata.cs`.
  - Bổ sung `options.GlobalLimiter` (`global_auth_concurrency`, `ConcurrencyLimiterOptions { PermitLimit = 10, QueueLimit = 0 }`) trong `Program.cs` kết hợp cùng `login_policy` (`5 req/s/IP`) để chạy **đồng thời** hai tầng bảo vệ trên `POST /api/v1/auth/login` và `POST /api/v1/auth/register` trong `AuthEndpoints.cs` (ngăn DDoS credential stuffing phân tán IP gây bão hòa CPU PBKDF2).

### Tests & Verification (Kiểm chứng Strict TDD & Clean Architecture)
- **Red -> Green TDD (`mcr.microsoft.com/dotnet/sdk:8.0` trong WSL Docker):**
  - Bổ sung 2 test trong `AuthLoginRateLimitingTests.cs` giả lập 11 IP khác nhau đồng thời vào `/login` và `/register` (giữ 10 request đầu in-flight qua `TaskCompletionSource`, bắn request thứ 11 từ IP mới).
  - Pha Red xác nhận lỗi khi chưa có limiter (request thứ 11 lọt vào dispatcher); pha Green đạt **11/11 Passed** (`AuthLoginRateLimitingTests` 4/4, `CleanArchitectureTests` 6/6, `DeterminismTests` 1/1; `0 Warning`, `0 Error`), xác nhận request thứ 11 trả HTTP `429 Too Many Requests` tức thì.
- **Kiểm toán kiến trúc (`Agent 4`):** Đạt **PASS** — tuân thủ đầy đủ `INV-01`, `INV-09`, `INV-10`, `INV-16`, `INV-18` và ranh giới Clean Architecture.

## [Perf - k6 Setup Token Pool for Realistic AI/DB Load] - 2026-12-06

### Changed (Cập nhật kịch bản Load Test)
- **Tối ưu `load-test.js` (`@agent1`):**
  - Chuyển toàn bộ thao tác đăng nhập `POST /api/v1/auth/login` vào hàm `setup()` để tạo tập `accessTokens` (`K6_AUTH_POOL_SIZE`, mặc định `5` phiên HttpOnly cookie tuần tự theo các IP riêng), loại bỏ hoàn toàn vòng lặp/retry đăng nhập trong thân VU (`default()`).
  - Tập trung 100% tải của 1.000 VUs vào `GET /api/v1/adaptive-learning/daily-reviews/today` và `POST /api/v1/tutor/chat` (SSE) để đo đúng năng lực DB và AI Tutor.

## [Chore - Local Load Testing Setup (2GB RAM / 2 vCPU, k6 & SSE)] - 2026-12-06

### Added (Bổ sung mới)
- **Cấu hình Docker Load Test (`docker-compose.loadtest.yml` & `.env.loadtest`):**
  - Tạo tệp override `docker-compose.loadtest.yml` kế thừa từ `docker-compose.prod.yml`, áp đặt giới hạn cứng tài nguyên dưới ngưỡng 2GB RAM / 2 vCPU cho 4 service cốt lõi (`backend-api`: `0.50 vCPU / 400M`, `postgres`: `0.70 vCPU / 768M`, `redis`: `0.30 vCPU / 256M`, `seq`: `0.30 vCPU / 384M`; tổng `1.80 vCPU / 1808M`).
  - Ép `AiOptions__UseRealAi=false` để kích hoạt `FakeAiTutorStreamingClient`, đồng bộ `mem_limit: 400m` + `DOTNET_GCHeapHardLimit=0x14000000` (~320MB) chống OOM Kill và mở port `5000:8080` cho kiểm thử local.
  - Bổ sung `.env.loadtest` (local-only, không chứa secret thật) đáp ứng toàn bộ biến bắt buộc khi parse `docker-compose.prod.yml` kèm tài khoản bootstrap cho k6.
- **Kịch bản Load Testing k6 (`load-test.js`):**
  - Thiết lập stages ramp-up từ `0` lên `1.000 VUs` trong 3 phút, giữ `1.000 VUs` trong 5 phút và ramp-down 30 giây.
  - Mô phỏng đầy đủ luồng per-VU: `POST /api/v1/auth/login` (lấy và kiểm tra `HttpOnly` cookie `errify_access_token`, tách `X-Forwarded-For` theo `__VU`), `GET /api/v1/adaptive-learning/daily-reviews/today`, và `POST /api/v1/tutor/chat` (đọc và phân tích toàn bộ luồng SSE `text/event-stream` đến `event: done` / `data: [DONE]` kèm custom metrics `sse_stream_duration`, `sse_chunks_received`, `sse_stream_completed`).
  - Tự động seed câu hỏi mẫu và lấy danh sách `questionId` thật trong `setup()`.
- **GitHub Actions Workflow (`.github/workflows/load-test.yml`):**
  - Tự động kích hoạt khi push vào `chore/loadtest-k6-2gb-2vcpu` hoặc trigger thủ công qua `workflow_dispatch` (hỗ trợ `mode: full | smoke`).
  - Cài đặt `k6`, build `backend-api`, chạy EF Core migration (`--migrate-only`), khởi chạy 4 service với giới hạn 2GB RAM / 2 vCPU, chạy `k6` kèm lấy mẫu `docker stats`, kiểm tra `OOMKilled` qua `docker inspect`, tải lên artifact `loadtest-results-*` và dọn dẹp stack (`down -v --remove-orphans`).

### Verified (Kiểm chứng)
- **Kiểm chứng cấu hình & cú pháp (Node.js `v22.12.0` + Docker Compose `v5.3.1` trên WSL `Ubuntu-24.04`):** **Đạt** — `docker compose --env-file .env.loadtest -f docker-compose.prod.yml -f docker-compose.loadtest.yml config -q` hợp lệ không cảnh báo sau khi bổ sung `pids: 256` vào `backend-api.deploy.resources.limits` (khớp `pids_limit: 256` trong `docker-compose.prod.yml`) và bỏ ký tự `$` chưa escape trong `.env.loadtest`.
- **Smoke test 1 VU trên WSL (`grafana/k6:latest`):** **Đạt 100%** (8/8 checks, `http_req_failed=0.00%`, `login p95=502.65ms`, `daily-reviews p95=148.17ms`, `sse_stream_completed=100%`, `sse_stream_duration=443.35ms`, 3 chunks + `[DONE]`).
- **Load test đầy đủ 1.000 VUs trên WSL (3m ramp-up + 5m hold + 30s ramp-down, giới hạn 1.80 vCPU / 1808M RAM):**
  - **Độ ổn định container & RAM:** **Đạt** — **0 OOMKilled / 0 Restart** trên cả 4 container (`errify-api` đỉnh `380.2MiB / 400MiB` nhờ `DOTNET_GCHeapHardLimit=0x14000000`, `errify-postgres` đỉnh `228.7MiB / 768MiB`, `errify-redis` đỉnh `8.21MiB / 256MiB`, `errify-seq` đỉnh `157.3MiB / 384MiB`; tổng đỉnh `~774MiB`).
  - **Hiệu năng & ngưỡng k6 (`K6_EXIT=99` — vượt ngưỡng ở mức 1.000 VUs / 0.50 vCPU):** `http_req_failed=78.99%` (`11,452 / 14,497`), `login p95=48.84s` (719/6,058 đạt), `daily-reviews p95=35.8s` (1,988/4,254 đạt), `sse_stream_completed=8.01%` (335/4,182 đạt, `p95=30s` timeout). Nguyên nhân gốc: bão hòa cứng `0.50 vCPU` trên `errify-api` (`~49–51%` CPU suốt toàn bộ bài test) do băm mật khẩu đồng thời khi login và bão hòa pool kết nối Npgsql mặc định (`MaxPoolSize=100`, `errify-postgres` chạm trần `106 PIDs`) gây `TaskCanceledException` (`HTTP 500`) khi `/api/v1/tutor/chat` chờ `RentAsync`.
## [Perf - Load Test Bottleneck Optimizations] - 2026-12-06

### Added & Changed (Tối ưu hiệu năng sau kiểm thử tải 1.000 VUs)
- **API Rate Limiting bảo vệ CPU băm mật khẩu (`Errify.Api`):**
  - Thêm policy `login_policy` trong `Program.cs` (`FixedWindowLimiter`: tối đa `5 request/giây` theo IP client, `QueueLimit = 0`, trả về HTTP `429 Too Many Requests` khi vượt ngưỡng) và gắn vào `POST /api/v1/auth/login` và `POST /api/v1/auth/register` trong `AuthEndpoints.cs`.
- **Redis Caching & Split Query cho luồng AI Tutor (`Errify.QuestionBank.Infrastructure`):**
  - Bổ sung `CachedQuestionBankGateway` (decorator dùng `IDistributedCache`, TTL `15 phút`, khóa `questionbank:tutor-context:{questionId:N}`, cơ chế fail-open an toàn khi Redis gặp lỗi) để giảm truy vấn PostgreSQL lặp lại trong `StreamTutorChatQueryHandler`.
  - Đăng ký decorator trong `QuestionBank.Infrastructure/DependencyInjection.cs` khi có `IDistributedCache` và thêm `.AsSplitQuery()` vào `QuestionBankGateway.GetTutorContextAsync`.
- **Tối ưu Npgsql Connection Pool & Command Timeout:**
  - Tạo `PostgresConnectionStringDefaults` trong `Errify.Api/Infrastructure/PostgresConnectionStringDefaults.cs` tự động áp dụng `Maximum Pool Size=200` và `Command Timeout=15` (đồng thời chuẩn hóa alias `Max Pool Size` nếu cấu hình dùng tên cũ và tôn trọng giá trị chỉ định tường minh) tại `Program.cs`.
  - Cập nhật chuỗi kết nối `ConnectionStrings__Postgres` với `;Maximum Pool Size=200;CommandTimeout=15` trong `docker-compose.yml` và `docker-compose.prod.yml`.

### Tests & Verification (Kiểm chứng Strict TDD & Clean Architecture)
- **Red -> Green TDD (`mcr.microsoft.com/dotnet/sdk:8.0` trong WSL Docker):**
  - Pha Red xác nhận lỗi biên dịch trước khi tạo `CachedQuestionBankGateway` và `PostgresConnectionStringDefaults`.
  - Bổ sung `AuthLoginRateLimitingTests.cs` (chứng minh `/login` và `/register` trả HTTP `429` khi vượt 5 req/s/IP) và `CachedTutorChatTests.cs` (mock `IDistributedCache` & `IQuestionBankGateway` cho `StreamTutorChatQueryHandler`, fail-open khi cache lỗi, kiểm chứng `PostgresConnectionStringDefaults`).
  - **Kết quả kiểm thử mục tiêu + kiến trúc:** **13/13 Passed** (`AuthLoginRateLimitingTests`, `CachedTutorChatTests`, `CleanArchitectureTests`, `DeterminismTests`; 0 Warning, 0 Error).
  - **Kết quả toàn bộ `Category=Unit` sau chỉnh sửa cuối:** **349/351 Passed** (toàn bộ test mới, kiến trúc và tất định đều Pass; 2 test fail còn lại là regression có sẵn trên `master` từ PR #49: `ChangeMyPassword_ShouldValidateCurrentPasswordAndHashNewPassword` và `AesGcmAiSecretProtector_ShouldEncryptDecryptSafely_AndMaskWithoutLeakingSecret`).
- **Kiểm toán kiến trúc (`Agent 4`):** Đạt **PASS** — không vi phạm `INV-01`, `INV-09`, `INV-10`, `INV-16`, `INV-18` và ranh giới Clean Architecture.
- **Kiểm thử tải lại trên WSL 2 (`Ubuntu-24.04`, 2GB RAM / 2 vCPU, commit `4bcc932` sau khi merge vào `master`):**
  - **Smoke 1 VU:** **PASS 100%** (8/8 checks, `http_req_failed=0.00%`, `login p(95)=373.88ms`, `daily-reviews p(95)=97.06ms`, `sse_stream_completed=100%`).
  - **Full 1.000 VUs (8m30s):**
    - Độ ổn định container: **0 OOMKill / 0 restart** (`errify-api` đỉnh `390.8 MiB / 400 MiB`, `errify-postgres` đỉnh `366.1 MiB / 768 MiB` và PIDs đạt `206` xác nhận pool `200` hoạt động và nhả kết nối linh hoạt, `errify-redis` tăng lên `13.96 MiB / 256 MiB` xác nhận Redis cache hoạt động, `errify-seq` đỉnh `175.6 MiB / 384 MiB`).
    - Cải thiện chất lượng endpoint dữ liệu: `daily-reviews` đạt **51.7%** (tăng từ 46.7%), `sse_stream_completed` đạt **12.00%** (tăng +50% tương đối từ 8.01%).
    - Nút thắt còn lại: `errify-api` vẫn chạm trần `0.50 vCPU` (`49–51% CPU`) do 1.000 VU giả lập 1.000 IP `X-Forwarded-For` khác nhau (mỗi IP có hạn mức riêng 5 req/s nên tổng login vẫn vượt khả năng PBKDF2 của 0.5 vCPU), khiến `http_req_failed=85.88%` (bao gồm các phản hồi `429` có `min=77.69µs` và timeout).

## [Security - Comprehensive Security Audit Remediation (Waves 1–4)] - 2026-12-06

### Fixed & Hardened (Vá lỗ hổng & Gia cố bảo mật)
- **Wave 1 (Mức độ Cao — `SEC-01` → `SEC-08`):**
  - **`Errify.Web` Auth (`SEC-01`):** Thay thế giải mã Base64 JWT không xác thực chữ ký trong `WebHostCookieAuthenticationHandler` bằng `IWebHostTokenVerifier` (`BackendWebHostTokenVerifier` xác thực qua `Errify.Api /api/v1/auth/me` kèm cache giới hạn 10.000 mục, TTL 30 giây); bổ sung `SizeLimit` và giới hạn độ dài token trên `ServerSideCookieBridge`.
  - **AI SSRF & Chống rò rỉ API Key (`SEC-02`):** Tạo `OutboundUrlGuard` chặn toàn bộ IP loopback/RFC1918/link-local/cloud metadata (`169.254.169.254`), tắt `AllowAutoRedirect`, gắn vào toàn bộ 5 `HttpClient` AI; cấm gửi `effective.ApiKey` đã lưu sang `BaseUrl` khác trong `TestAiConnectionCommand`, `TestAiTtsCommand`, `ListAiModelsQuery`, `RunAiPlaygroundCommand`.
  - **Chống liệt kê User/Admin & Lộ hồ sơ riêng tư (`SEC-03`):** Bỏ tìm kiếm theo `NormalizedEmail` trong `IdentityRepository.SearchUsersDirectoryAsync`, ẩn `EmailPreview` và `Role` với người xem không phải chủ sở hữu/Admin, lọc `ProfilePublic`, không trả `Bio`/`EmailPreview` cho hồ sơ `IsPrivate`, và gắn rate limit `user-search`.
  - **Rate Limiting, OTP Lockout & Reset Poisoning (`SEC-04`, `SEC-05`):** Gắn rate limit `auth-strict` và `auth-otp` cho toàn bộ `/api/v1/auth/*`; vô hiệu hóa OTP cũ khi `ResendEmailOtpCommand` phát hành OTP mới; thêm đếm sai & khóa tài khoản ở `VerifyEmailCommand` và `ChangeMyPasswordCommand`; bỏ tham số `ResetBaseUrl` và nhánh fallback `Origin`/`Host` không tin cậy ở `AuthEndpoints.ForgotPasswordAsync`.
  - **Chống Zip Bomb (`SEC-06`):** Giới hạn đọc stream thực tế trong `ZipDictationPackParser` (text ≤ 2 MB, audio ≤ 15 MB, tổng giải nén ≤ 100 MB, tối đa 200 mục) và chặn tham chiếu lặp audio.
  - **Tách khóa mã hóa DB & Fail-Fast (`SEC-07`):** Nâng cấp `AesGcmAiSecretProtector` (`v2:`) và `AesIdentitySecretProtector` (`enc2:`) dùng HKDF-SHA256 tương thích ngược với dữ liệu `v1:`/`enc1:`, hỗ trợ `Identity:EncryptionKey` riêng và fail-fast ngoài môi trường `Development`.
  - **Hạ tầng Production & CD (`SEC-08`):** Cấu hình `ForwardedHeadersOptions` với dải mạng Docker RFC1918 trong `Errify.Api/Program.cs`; bắt buộc `PROD_SSH_KNOWN_HOSTS` + `StrictHostKeyChecking=yes` trong `.github/workflows/cd.yml`; tách `/var/run/docker.sock` của Traefik qua `tecnativa/docker-socket-proxy` chỉ đọc trong `docker-compose.prod.yml`.
- **Wave 2 (Mức độ Trung bình — `SEC-09` → `SEC-16`):**
  - Chặn URL `javascript:`/`data:`/`vbscript:` trong `SafeMarkdownRenderer` (`SEC-09`); chặn `/metrics` không phân biệt hoa/thường (`(?i)^/metrics`) trên Traefik (`SEC-10`).
  - Thu hồi toàn bộ Refresh Token khi đổi mật khẩu, khóa tài khoản hoặc hạ quyền Admin (`SEC-11`); giới hạn `UserMessage <= 2000` và `max_tokens = 1024` cho AI Tutor (`SEC-12`).
  - Kiểm tra `IsPublished` cho `GetDictationAudioQuery` và `SubmitDictationAttemptCommand` (`SEC-13`); giới hạn `SubmittedText <= 5000` (`SEC-16a`).
  - Chuyển `GuestPracticeQuotaStore` sang `MemoryCache` có `SizeLimit = 50_000` và bỏ tin cậy header `X-Errify-Guest-Id` (`SEC-14`); bỏ nhận `ExternalKey` từ người dùng thường trong `QuestionContributionEndpoints` (`SEC-15`).
  - Chuyển tổng hợp `DonationRecordRepository.GetLeaderboardAsync` sang truy vấn SQL (`CountAsync`/`SumAsync`/`Take`) và thêm `[RequestSizeLimit(6 MB)]` cho `/api/v1/audio/stt` (`SEC-16b`, `SEC-16c`).
- **Wave 3 & Wave 4 (Gia cố Container, Headers & Hygiene — `SEC-17` → `SEC-24`):**
  - Thêm Security Headers middleware cho `Errify.Api` và `Errify.Web`, siết `ForwardedHeadersOptions` ở `Errify.Web`, bổ sung CSP/Permissions-Policy cho `security-headers-api` trên Traefik.
  - Chạy container non-root (`USER $APP_UID`), thêm `cap_drop: [ALL]`, `mem_limit`/`pids_limit`, bật `internal: true` trên `errify-internal`, pin phiên bản `cloudflared`, loại bỏ `source`/`eval` và áp `umask 077` cho backup trong `deploy.sh`, loại trừ `.env*`/`backups/` trong `.dockerignore`.
  - Lấy `IsAuthenticated` từ `httpContext.User` ở `AnalyticsEndpoints`; lọc `ApprovalStatus == Approved` ở `QuestionBankGateway`; ẩn `ex.Message` thô ở `SynthesizeSpeechQuery`; sửa trailing separator ở `LocalDictationAudioStorage.ResolveSafePath`; chặn Open Redirect ở `AuthPromptModal`; chặn crash placeholder ở `ExplanationHighlightRenderer`; sanitize `X-Correlation-Id` ở `CorrelationIdResolver`.

### Tests & Verification (Kiểm chứng)
- Bổ sung bộ test hồi quy bảo mật `tests/Errify.Tests/Unit/Security/SecurityAuditRemediationTests.cs` và cập nhật `BffAuthAndF5SessionTests.cs`, `UserDirectorySearchTests.cs`.
- **Lưu ý môi trường:** Host Windows và WSL `Ubuntu-24.04` hiện chưa cài `.NET 8 SDK` và `Docker`, nên chưa thể chạy `dotnet build` / `dotnet test` cục bộ; đã rà soát tĩnh toàn bộ thay đổi và khuyến nghị chạy kiểm chứng qua CI GitHub Actions hoặc container `mcr.microsoft.com/dotnet/sdk:8.0`.

## [Fix & Feat - Reflex Input Stability, Progress Separation & Session Config] - 2026-12-04

### Fixed (Sửa lỗi)
- **Lỗi nhân đôi ký tự khi gõ (`re` → `rere`) trên `ReflexTrainer.razor`:**
  - Loại bỏ `@oninput` + `value="@_currentInput"` vốn gây re-render SignalR theo từng phím trong Blazor `InteractiveServer`.
  - Chuyển sang `<form @onsubmit="SubmitCurrentAsync" @onsubmit:preventDefault>` kết hợp `@onchange`, `@key` theo lượt nhập và helper JS `wwwroot/js/reflexInput.js` (`errifyReflex.getValue` / `clearAndFocus`) để đọc giá trị DOM trực tiếp khi nộp bài mà không re-render khi đang gõ.
- **Lỗi số câu còn lại tăng lên khi qua câu mới:**
  - Tách biệt bộ đếm **câu chính (`!IsReviewItem`)** và **câu ôn lại (`IsReviewItem`)** trên thanh tiến độ của `ReflexTrainer.razor`, đảm bảo tổng số câu chính và số câu còn lại giữ đúng theo cấu hình phiên, đồng thời hiển thị riêng badge `Ôn lại: X / Y` khi có câu sai cần ôn ở cuối phiên.

### Added & Changed (Tính năng mới & Nâng cấp)
- **Cấu hình số câu & thì luyện tập cho Phản xạ (`/reflex`):**
  - Thêm giao diện thiết lập phiên trên `ReflexTrainer.razor` cho phép chọn nhanh số lượng câu (`10`, `16`, `20`, `30`, `50`) hoặc nhập tùy ý (`5–100`), và chọn thì luyện tập (`Mặc định`, `Tất cả 12 thì`, hoặc 1 trong 12 thì cụ thể).
  - Mở rộng `ReflexLearningEndpoints`, `StartReflexSessionCommand`, `IQuestionBankGateway`, `QuestionBankGateway`, `IErrifyApiClient` và `ErrifyApiClient` hỗ trợ `QuestionCount` và `TenseGroup` (giữ nguyên tương thích ngược khi bỏ trống).
  - Cập nhật `ReflexTrainerBunitTests.cs` và `ReflexSessionTests.cs` kiểm chứng luồng thiết lập cấu hình, tách tiến độ câu chính/ôn lại và chọn số câu/thì.

### Verified (Kiểm chứng)
- `dotnet build Errify.sln` (qua container `mcr.microsoft.com/dotnet/sdk:8.0`): **Đạt** (0 Warning, 0 Error).
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build --filter "Category=Unit"` (qua container `mcr.microsoft.com/dotnet/sdk:8.0`): **331/331 Passed** (0 Failed, 0 Skipped).

## [Feat - 12 English Tenses Reflex Dataset (12,000 Sentences)] - 2026-12-04

### Added & Changed (Tính năng mới & Nâng cấp)
- **Module `QuestionBank`:**
  - Mở rộng `ReflexTenseGroup` từ 2 thì lên đủ **12 thì chuẩn tiếng Anh** (`PresentSimple`, `PresentContinuous`, `PresentPerfect`, `PresentPerfectContinuous`, `PastSimple`, `PastContinuous`, `PastPerfect`, `PastPerfectContinuous`, `FutureSimple`, `FutureContinuous`, `FuturePerfect`, `FuturePerfectContinuous`), giữ nguyên mã số `PastSimple = 1` và `PresentSimple = 2` để tương thích ngược.
  - Cập nhật `ReflexQuestion.GetErrorPatternCode()`, `CreateAdminReflexQuestionCommand`, `UpdateAdminReflexQuestionCommand` và `ImportAdminReflexQuestionsCommand` (nâng giới hạn batch từ `200` lên `1.200` câu/lần qua `QuestionBankErrors.ReflexBatchTooLarge`).
- **Blazor Admin UI (`AdminReflexSection.razor`):**
  - Cập nhật bộ lọc và form Thêm/Sửa hiển thị đầy đủ 12 thì kèm tên tiếng Việt; nâng giới hạn đọc file JSON import lên `5 MB`.
- **Công cụ sinh dữ liệu & Bộ mẫu 12.000 câu (`tools/Errify.ReflexSeedGenerator`, `seeds/reflex/*.json`):**
  - Xây dựng công cụ `Errify.ReflexSeedGenerator` sinh tất định **1.000 câu phản xạ cho mỗi thì (tổng 12.000 câu)**, trải đều 6 nhóm chủ đề từ đời sống (`DailyLife`, `StudyHealth`, `TravelSocial`) đến công việc (`Office`, `Tech`, `Business`), đầy đủ động từ quy tắc và bất quy tắc, tích hợp tự kiểm chứng qua `ReflexQuestion.Create(...)`.
  - Xuất 12 tệp JSON chuẩn UTF-8 tại `seeds/reflex/01-present-simple.json` .. `12-future-perfect-continuous.json`.
- **Kiểm thử (`Errify.Tests`):**
  - Bổ sung `ReflexQuestion_Create_ShouldSupportAllTwelveTenses` trong `ReflexQuestionTests.cs` và cập nhật `AdminReflexQuestionsIntegrationTests.cs` kiểm chứng import đa thì (`FuturePerfect`).

### Verified (Kiểm chứng)
- `dotnet run --project tools/Errify.ReflexSeedGenerator -- --out seeds/reflex` (qua container `mcr.microsoft.com/dotnet/sdk:8.0`): **Đạt** (`VALIDATED OK: 12000 reflex sentences across 12 tenses (1000 each)`).
- `dotnet build Errify.sln` (qua container `mcr.microsoft.com/dotnet/sdk:8.0`): **Đạt** (0 Warning, 0 Error).
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "Category=Unit" --no-build` (qua container `mcr.microsoft.com/dotnet/sdk:8.0`): **329/329 Passed** (0 Failed, 0 Skipped).

## [Feat - Reflex Single-Card Sequential Flow & Admin Reflex CRUD/Import] - 2026-12-04

### Added & Changed (Tính năng mới & Nâng cấp)
- **Tài liệu kế hoạch (`docs/03-plan.md`, `docs/04-tasks.md`):**
  - Cập nhật đặc tả Phase 2.5 theo luồng **Single-Card Sequential Flow** (`/reflex`) và phân quyền quản trị dữ liệu Reflex cho Admin (`/admin`, `AdminOnly`).
- **Module `QuestionBank`:**
  - Bổ sung entity `ReflexQuestion` (`SentenceTemplate`, `BaseVerb`, `CorrectAnswer`, `SignalTag`, `TenseGroup` `PastSimple`/`PresentSimple`, `RuleVi`, `IsIrregular`, `ExternalKey`) cùng enum `ReflexTenseGroup` và migration `20261204000002_AddReflexQuestions` (`question_bank.reflex_questions`).
  - Cập nhật `ReflexSignalSeeder` seed sẵn 16 câu mẫu chuẩn (bao gồm cặp đối chiếu `She cooked <yesterday>` / `She cooks <every day>` và nhóm động từ bất quy tắc `go/went`, `eat/ate`, `see/saw`, `take/took`).
  - Cập nhật `QuestionBankGateway.GetReflexClusteredQuestionsAsync` sinh đúng trình tự 16 câu (`4 Blocked Past -> 4 Blocked Present -> 8 Mixed`, bảo toàn `INV-01` & `INV-10`) và `EvaluateReflexAttemptAsync` chấm `Trim()` không phân biệt hoa/thường kèm đúng 1 nhãn lỗi thì chuẩn.
  - Bổ sung `IReflexQuestionRepository`, `ReflexQuestionRepository`, các Command/Query CRUD + Import JSON hàng loạt (`ListAdminReflexQuestionsQuery`, `CreateAdminReflexQuestionCommand`, `UpdateAdminReflexQuestionCommand`, `DeleteAdminReflexQuestionCommand`, `ImportAdminReflexQuestionsCommand`).
- **Host API (`Errify.Api`):**
  - Bổ sung `AdminReflexQuestionEndpoints` tại `/api/v1/admin/reflex-questions` (`GET`, `POST`, `PUT /{id}`, `DELETE /{id}`, `POST /import` — policy `AdminOnly`).
  - Nâng cấp `ReflexLearningEndpoints` hỗ trợ `ResponseTimeMs` trong `/attempt`.
- **Module `Learning`:**
  - Nâng cấp `ReflexSession` & `ReflexSessionItem` cùng migration `20261204000002_UpgradeReflexSessionItemsForReviewAndMetrics`: lưu `Phase`, `BaseVerb`, `IsReviewItem`, `ResponseTimeMs`; khi sai lần đầu tự động ghi nhận lỗi vào Outbox (`INV-16`) và khử trùng đưa câu sai xuống cuối phiên để ôn lại 1 lần; tổng kết cuối phiên gồm điểm pha Mixed, trung vị thời gian phản xạ (giây/câu) và danh sách câu đã sai.
- **Blazor UI (`Errify.Web`):**
  - Nâng cấp `/reflex` (`ReflexTrainer.razor`) sang **Single-Card Sequential Flow**: chỉ render 1 câu duy nhất tại trung tâm, thanh tiến độ `Câu X/Y`, auto-focus, `Enter` gửi liên tục, sai tại chỗ hiện đáp án đúng + 1 dòng quy tắc và bắt gõ lại đúng mới mở khóa sang câu tiếp theo, hiển thị thẻ tổng kết cuối phiên.
  - Bổ sung tab **Luyện phản xạ** trong `/admin` (`Admin.razor` + `AdminReflexSection.razor`): bảng danh sách lọc theo `SignalTag`/thì/từ khóa, form Thêm/Sửa/Xóa, nút **Tải JSON mẫu** (`reflex-questions-template.json` qua `errifyFile.downloadText`) và khung **Import JSON** báo lỗi chi tiết theo từng mục.
- **Kiểm thử (`Errify.Tests`):**
  - Thêm `ReflexQuestionTests`, `AdminReflexQuestionsIntegrationTests`, `AdminReflexSectionBunitTests`; cập nhật `ReflexSessionTests`, `ReflexLearningIntegrationTests` và `ReflexTrainerBunitTests`.

### Verified (Kiểm chứng)
- `dotnet format Errify.sln --verify-no-changes`: **Đạt** (0 lỗi định dạng).
- `dotnet build Errify.sln --configuration Release --no-restore`: **Đạt** (0 Warning, 0 Error).
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --configuration Release --no-build --filter "Category!=Integration"`: **327/328 Passed** (tất cả `ReflexQuestionTests`, `ReflexSessionTests`, `QuestionBankReflexTests`, `ReflexTrainerBunitTests`, `AdminReflexSectionBunitTests`, `CleanArchitectureTests`, `DeterminismTests` đều Passed; 1 test bUnit không liên quan `AiTutorChat_WhenStreamSucceeds_ShouldAppendChunksRenderMarkdownAndAnnounceOnComplete` timeout khi chạy song song).
- Integration Tests (PostgreSQL Testcontainers): `AdminReflexQuestionsIntegrationTests` & `ReflexLearningIntegrationTests` **Passed**.

## [Feat - HTML Email Templates (Moma Cloud Style)] - 2026-12-04

### Added & Changed (Tính năng mới & Nâng cấp)
- **HTML Email Layout dùng chung (`Errify.Notifications.Contracts`):**
  - Xây dựng `ErrifyEmailLayoutBuilder` cùng các model `ErrifyEmailTemplateSpec`, `ErrifyEmailParagraph`, `ErrifyEmailTextRun` và `ErrifyRenderedEmail` (table-based responsive HTML với nền `#F4F5F7`, card `#FFFFFF` bo góc `12px`, header thương hiệu `Errify` màu `#1D4ED8`, nút CTA `#1D4ED8`, chữ ký `Trân trọng, Đội ngũ Errify`, đường kẻ `<hr>` và liên kết dự phòng copy-paste).
  - Bắt buộc `WebUtility.HtmlEncode` toàn bộ dữ liệu động chống XSS và luôn sinh kèm `PlainTextBody` song song với `HtmlBody`.
- **Module `Identity` (`Errify.Identity.Contracts`, `Errify.Identity.Application`, `Errify.Identity.Infrastructure`):**
  - Bổ sung `IIdentityEmailGateway` & `UserEmailContact` trong `.Contracts`, triển khai `IdentityEmailGateway` để các module khác tra cứu thông tin người dùng và gửi email qua cấu hình SMTP của hệ thống mà không vi phạm ranh giới Clean Architecture.
  - Nâng cấp `EmailTemplateBuilder`, `SmtpEmailVerificationNotifier`, `SmtpPasswordResetNotifier` và `TestAdminSmtpEmailCommandHandler` (`ISmtpEmailSender.SendTestEmailAsync`) sử dụng `ErrifyEmailLayoutBuilder`, loại bỏ hoàn toàn HTML raw cứng ở tầng Application.
- **Module `Notifications` (`Errify.Notifications.Application`, `Errify.Notifications.Infrastructure`):**
  - Bổ sung abstraction `IEmailNotificationSender` và triển khai `SmtpEmailNotificationSender` dùng `ErrifyEmailLayoutBuilder` + `IIdentityEmailGateway`.
  - Tích hợp gửi email thông báo tự động trong `StreakAtRiskEventHandler` (CTA *"Vào học ngay"*) và `DailyReviewQueueGeneratedEventHandler` (CTA *"Bắt đầu ôn tập ngay"*).
- **Kiểm thử (`Errify.Tests`):**
  - Thêm `ErrifyEmailLayoutBuilderTests` kiểm chứng bố cục HTML, plain-text fallback, mã hóa chống XSS và `SmtpEmailNotificationSender`; cập nhật `IdentityDomainAndApplicationTests` và `NotificationsModuleTests`.

### Verified (Kiểm chứng)
- `dotnet format Errify.sln --verify-no-changes`: **Đạt** (0 lỗi định dạng).
- `dotnet build Errify.sln --configuration Release`: **Đạt** (0 Warning, 0 Error).
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --configuration Release --no-build --filter "Category!=Integration"`: **322/323 Passed** (tất cả `ErrifyEmailLayoutBuilderTests`, `IdentityDomainAndApplicationTests`, `NotificationsModuleTests`, `CleanArchitectureTests`, `DeterminismTests` đều Passed; 1 test bUnit không liên quan `AiTutorChat_WhenStreamDisconnectsMidway_ShouldPreservePartialTextAndShowAlert` bị timeout).

## [Feat - Signal-Cluster Reflex Trainer (Reflex Signal Drilling)] - 2026-12-04

### Added (Tính năng mới)
- **Tài liệu kế hoạch (`docs/03-plan.md`, `docs/04-tasks.md`):**
  - Bổ sung đặc tả Phase 2.5 — **Signal-Cluster Reflex Trainer** và danh sách task TDD (`P2.5-01` đến `P2.5-03`).
- **Module `QuestionBank`:**
  - Bổ sung thuộc tính `SignalTag` (`varchar(100)`, index `ix_questions_signal_tag`) cho entity `Question` cùng migration `20261204000001_AddQuestionSignalTag`.
  - Tạo `ReflexSignalSeeder` (khởi tạo idempotent ở startup trong `Program.cs` bằng `TimeProvider`) cung cấp sẵn 4 cụm dấu hiệu (`<yesterday>`, `<every day>`, `<at the moment>`, `<since 2020>`, mỗi cụm 4 câu ngắn).
  - Mở rộng `IQuestionBankGateway` với `GetReflexClusteredQuestionsAsync` (gom cụm theo `SignalTag`, ưu tiên `ErrorPatternCode` yếu, trộn bằng `IRandom` chuẩn `INV-10`, không lộ đáp án chuẩn `INV-01`) và `EvaluateReflexAttemptAsync` (chấm gõ phím trực tiếp hoặc chọn nhanh).
- **Module `Learning` & Host API (`Errify.Api`):**
  - Bổ sung aggregate `ReflexSession` & `ReflexSessionItem` cùng migration `20261204000001_AddReflexSessions` (`learning.reflex_sessions`, `learning.reflex_session_items`).
  - Triển khai `StartReflexSessionCommand` (tích hợp `IErrorAnalysisGateway.GetTopErrorsAsync`), `GetReflexSessionQuery` và `SubmitReflexAttemptCommand` (chấm tức thì; nếu sai ở lần thử đầu tiên vẫn phát `QuestionFailedIntegrationEvent` qua Outbox chuẩn `INV-16`, đồng thời chặn chuyển câu cho tới khi người dùng gõ lại đúng).
  - Bổ sung nhóm endpoint `ReflexLearningEndpoints` tại `/api/v1/learning/reflex-sessions` (`POST /`, `GET /{sessionId}`, `POST /{sessionId}/attempt`).
- **Blazor UI (`Errify.Web`):**
  - Xây dựng trang `/reflex` (`ReflexTrainer.razor` + `ReflexTrainer.razor.css`) và gắn điều hướng `"Phản xạ nhanh"` trên `NavMenu.razor`: hiển thị cụm câu theo dấu hiệu, tự động focus ô nhập active, gửi liên tục bằng `Enter`, báo sai + hiện đáp án/giải thích ngay tại dòng khi sai và giữ nguyên focus tại chỗ.

### Verified (Kiểm chứng)
- `dotnet format Errify.sln --verify-no-changes`: **Đạt** (0 lỗi định dạng).
- `dotnet build Errify.sln --configuration Release --no-restore`: **Đạt** (0 Warning, 0 Error).
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "Category!=Integration"`: **320/320 Passed** (bao gồm `QuestionBankReflexTests`, `ReflexSessionTests`, `ReflexTrainerBunitTests`, `CleanArchitectureTests`, `DeterminismTests`).
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "FullyQualifiedName~ReflexLearningIntegrationTests"` (PostgreSQL Testcontainers): **1/1 Passed**.

## [Feat - Dictation 100 Samples ZIP Pack] - 2026-12-02

### Added (Tính năng mới)
- **Bộ dữ liệu 100 mẫu nghe & viết lại ([dictation-100-samples.json](file:///d:/Learn/Errify/scripts/dictation-100-samples.json)):**
  - Bao gồm 100 câu tiếng Anh trải đều các chủ đề (đời sống, mua sắm, du lịch, công sở, sức khỏe, công nghệ, học tập, môi trường, kinh doanh, học thuật) từ trình độ A2 đến C1.
  - Phân bổ cân đối 50 giọng nam (`en-US-GuyNeural`, `en-US-AndrewNeural`, `en-US-BrianNeural`, `en-GB-RyanNeural`) và 50 giọng nữ (`en-US-JennyNeural`, `en-US-AriaNeural`, `en-US-AvaNeural`, `en-GB-SoniaNeural`).
- **Script sinh audio & đóng gói ZIP ([generate-dictation-pack.mjs](file:///d:/Learn/Errify/scripts/generate-dictation-pack.mjs)):**
  - Sử dụng `msedge-tts` và `jszip` để tổng hợp 100 tệp `.mp3` (`audio/001.mp3` – `audio/100.mp3`) kèm `manifest.json` và `README.txt`, xuất ra `artifacts/dictation-packs/errify-dictation-100-samples.zip` (2,78 MB).
- **Unit Test kiểm chứng bộ dữ liệu & gói ZIP ([DictationSampleDatasetTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Dictation/DictationSampleDatasetTests.cs)):**
  - Kiểm tra cấu trúc 100 mẫu (50 nam, 50 nữ) và xác minh tệp `.zip` đọc qua `ZipDictationPackParser.Parse` hợp lệ 100%.

### Verified (Kiểm chứng)
- `node scripts/generate-dictation-pack.mjs`: Tổng hợp thành công 100/100 tệp `.mp3`, đóng gói `errify-dictation-100-samples.zip` (2,78 MB, 2.917.605 bytes).
- `dotnet build tests/Errify.Tests/Errify.Tests.csproj --no-restore --disable-build-servers -m:1`: **PASS** (0 Warnings, 0 Errors).
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build --filter "Category=Unit"`: **PASS** (299/299 passed, 0 failed, 0 skipped).
## [Feat - Forgot Password (5m Link), HTML Email Templates, Hide Verify Email Input & Auto Refresh on 401] - 2026-12-04

### Added (Tính năng mới)
- **Quên mật khẩu gửi liên kết đặt lại có hạn 5 phút (`Errify.Identity.*`, `Errify.Api`, `Errify.Web`):**
  - Thêm entity `PasswordResetToken` và migration `20261204000001_AddPasswordResetTokens` (`identity.identity_password_reset_tokens`) với token hash SHA-256, thời hạn chính xác **5 phút**, sử dụng một lần (`UsedAtUtc`).
  - Thêm `ForgotPasswordCommand` (cooldown 60 giây, vô hiệu hóa token cũ chưa dùng, chống dò email), `ResetPasswordCommand` (đổi mật khẩu, xóa trạng thái lockout nếu có, thu hồi toàn bộ refresh token đang hoạt động) và `ValidatePasswordResetTokenQuery`.
  - Thêm 3 endpoint ẩn danh trong `AuthEndpoints`: `POST /api/v1/auth/forgot-password`, `GET /api/v1/auth/reset-password/validate`, `POST /api/v1/auth/reset-password`.
  - Bổ sung `EmailOptions.WebBaseUrl` (`Email__WebBaseUrl` trong `docker-compose.yml` và `docker-compose.prod.yml`) để tạo đường dẫn đặt lại mật khẩu chính xác.
  - Thêm trang Blazor `/forgot-password` (`ForgotPassword.razor`) và `/reset-password` (`ResetPassword.razor`), cùng liên kết `"Quên mật khẩu?"` trên `Login.razor` và khai báo public path trong `MainLayout.razor`.
- **Mẫu email HTML chuyên nghiệp (`EmailTemplateBuilder.cs`):**
  - Thiết kế layout email HTML responsive (tương thích Gmail/Outlook/Apple Mail) với header Errify, khung mã OTP nổi bật (hiệu lực 15 phút) cho `SmtpEmailVerificationNotifier` và nút CTA + khung cảnh báo thời hạn 5 phút + link dự phòng cho `SmtpPasswordResetNotifier`.

### Changed & Fixed (Thay đổi & Sửa lỗi)
- **Ẩn ô nhập email khi xác thực OTP (`VerifyEmail.razor`):**
  - Loại bỏ hoàn toàn `#verify-email-input` và biến `_manualEmail`; trang `/verify-email` chỉ dùng email từ phiên đăng nhập hoặc query `?email=...` và hiển thị hướng dẫn đăng nhập/đăng ký nếu chưa xác định được email.
- **Tự động refresh token khi gặp lỗi `401 Unauthorized` trong phiên Blazor (`AuthCookieDelegatingHandler.cs`, `AuthCookieStore.cs`):**
  - Khi access token hết hạn trong lúc người dùng đang ở trong phiên Blazor Server (không reload trang) và thao tác gọi API trả về `401`, `AuthCookieDelegatingHandler` tự động đồng bộ qua `AuthCookieStore.RefreshLock` để gọi `POST /api/v1/auth/refresh` đúng 1 lần, cập nhật cookie mới và retry lại request gốc.

### Verified (Kiểm chứng)
- Chạy `docker run --rm -v "$(pwd):/src" -v errify_nuget:/root/.nuget/packages -w /src mcr.microsoft.com/dotnet/sdk:8.0 dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "Category=Unit" --verbosity minimal`: **312/312 Passed** (Failed: 0, Skipped: 0), bao gồm các unit test cho `PasswordResetToken`, `ForgotPasswordCommandHandler`, `ResetPasswordCommandHandler`, `ValidatePasswordResetTokenQueryHandler`, `EmailTemplateBuilder`, `AuthCookieDelegatingHandler` (auto-refresh on 401) và bUnit tests trong `VerifyEmailAndPasswordResetBunitTests`.

## [Fix - Mobile Topbar Dropdowns & Dictation Focused Layout] - 2026-12-03

### Fixed (Sửa lỗi)
- **Topbar & Dropdown trên Android/iOS (`MainLayout.razor.css`, `UserSearchBar.razor.css`, `NotificationBell.razor`, `NotificationBell.razor.css`, `UserAccountMenu.razor.css`):**
  - Sửa quy tắc `@media (max-width: 600px)` trong `MainLayout.razor.css` giữ `.topbar-inner` trên một hàng (`flex-wrap: nowrap`), đặt `flex: 1 1 0%; min-width: 0;` cho `.topbar-left` và `.topbar-search` cùng `min-width: 0;` cho `.user-search-wrapper` / `.user-search-input-box` / `.user-search-input` để nút thông báo và icon trang cá nhân không bị đẩy xuống dòng dưới.
  - Bổ sung `.notif-backdrop` cho `NotificationBell.razor` để chạm ra ngoài đóng danh sách thông báo trên thiết bị cảm ứng.
  - Định vị `.notif-dropdown` và `.user-menu-dropdown` trên màn hình nhỏ (`<= 600px`) bằng `position: fixed; left: 0.75rem; right: 0.75rem; margin-left: auto;` để nội dung menu luôn nằm gọn trong khung nhìn, không bị cắt/tràn qua góc trái.
- **Trang Nghe & Viết lại (`Dictation.razor`, `Dictation.razor.css`):**
  - Bỏ cột danh sách toàn bộ bộ bài nghe (`pack-sidebar`) và danh sách toàn bộ các đoạn (`item-pills`); chuyển sang bố cục một cột tập trung vào 3 khối: **Khối nghe**, **Khối viết lại** và **Khối giải thích** (kèm bộ chọn `<select>` gọn khi có nhiều bộ bài và nút `← Trước` / `Tiếp →` khi có nhiều đoạn).

### Verified (Kiểm chứng)
- Chạy `dotnet build Errify.sln --configuration Release --no-restore`: **Đạt** (0 Warning, 0 Error).
- Chạy `dotnet test tests/Errify.Tests/Errify.Tests.csproj --configuration Release --no-build --filter "Category!=Integration"`: **297/297 Passed** (Failed: 0, Skipped: 0).

## [Fix - AuthAndUserProfileTests Email Verification Config] - 2026-12-03

### Fixed (Sửa lỗi)
- **Khắc phục lỗi `KeyNotFoundException` trong integration test `AuthAndUserProfileTests` (`tests/Errify.Tests/Integration/AuthAndUserProfileTests.cs`):**
  - Bổ sung cấu hình `Email:RequireEmailVerification = "true"` cho `WebApplicationFactory<Program>` trong `InitializeAsync()` để `RegisterCommandHandler` kích hoạt `IEmailVerificationNotifier.NotifyAsync(...)` khi đăng ký tài khoản kiểm thử.
  - Bổ sung bước gọi `/api/v1/auth/verify-email` cho `learner.b@errify.vn` bằng token ghi nhận từ `InMemoryVerificationNotifier` trước khi `learner.b@errify.vn` gọi `PATCH /api/v1/users/me/privacy` (tránh bị `EmailVerificationGateMiddleware` chặn với mã 403).
  - Cải tiến `InMemoryVerificationNotifier.GetLatestToken` dùng `TryGetValue` để báo lỗi rõ ràng khi chưa có token nào được ghi nhận cho email.

### Verified (Kiểm chứng)
- Chạy `dotnet build Errify.sln --configuration Release --no-restore`: **Đạt** (0 Warning, 0 Error).
- Chạy `dotnet test tests/Errify.Tests/Errify.Tests.csproj --configuration Release --no-build --filter "Category!=Integration"`: **297/297 Passed** (Failed: 0, Skipped: 0).
- Chạy `dotnet test tests/Errify.Tests/Errify.Tests.csproj --configuration Release --no-build --blame-hang-timeout 120s`: 296 Passed; 11 integration tests (dùng Testcontainers/PostgreSQL) không thể thực thi trên máy local do Docker daemon chưa chạy (`Docker is either not running or misconfigured`).

## [Fix - QA Bugs L1–L10 & Admin Mobile Responsive] - 2026-12-03

### Fixed (Sửa lỗi)
- **L1 & L10 — Nghe & Chép (`Dictation.razor`, `dictationAudio.js`):**
  - Bổ sung kiểm tra trạng thái lỗi tải audio (`_audioError`), `element.error` / `networkState === 3` khi phát; khi audio không tải được thì khóa ô nhập, vô hiệu hóa nút phát/nghe lại và hiển thị huy hiệu `"Lỗi tải audio"` thay vì `"Đã mở khóa (1x)"`.
- **L2 & L3 — Tìm kiếm người dùng ở Header (`UserSearchBar.razor`, `UserSearchBar.razor.css`):**
  - Bỏ binding `value="@_query"` đè DOM khi gõ nhanh qua Blazor Server SignalR (dùng `@key="_inputKey"` để reset khi xóa), khắc phục tình trạng rớt ký tự.
  - Đổi `type="search"` sang `type="text"` để loại bỏ nút `✕` mặc định trùng lặp của trình duyệt, và nâng `z-index: 796` cho `.user-search-input-box` để nút `"✕ Xóa từ khóa"` và ô nhập không bị `.user-search-backdrop` che khi danh sách gợi ý mở.
- **L4 & L6 — Chọn câu hỏi & Hàng đợi ôn tập (`QuestionBankGateway.cs`):**
  - Bổ sung `BuildTemplateSignature` và cơ chế over-fetch + lọc trùng khuôn mẫu câu trong `SelectRandomPromptsAsync`, tránh lặp lại các câu cùng khuôn mẫu trong hàng đợi Ôn tập hôm nay và phiên Luyện tập.
- **L5 & L7 — Luyện tập & Tổng kết phiên (`IQuestionBankGateway.cs`, `QuestionBankGateway.cs`, `LearningSessionModels.cs`, `SubmitAnswerCommand.cs`, `GuestLearningEndpoints.cs`, `LearningModels.cs`, `Practice.razor`, `Practice.razor.css`):**
  - Trả về `CorrectAnswerOptionId` từ API chấm điểm để tô xanh đáp án đúng ngay trong danh sách lựa chọn khi người dùng trả lời sai (cả chế độ đăng nhập và chế độ khách).
  - Trả về `EarnedXp` khi hoàn tất phiên học và bổ sung phần xem lại từng câu hỏi (trạng thái Đúng/Sai, đáp án đã chọn, đáp án đúng và giải thích) trên màn hình tổng kết phiên.
- **L8 — Điều hướng SPA (`MainLayout.razor`, `MainLayout.razor.css`, `Home.razor`):**
  - Bổ sung thanh tiến trình `.spa-nav-progress` qua `RegisterLocationChangingHandler` khi chuyển trang và đặt `_isLoading = true` đồng bộ ngay đầu `OnInitializedAsync` trên Dashboard.
- **L9 — Trang Xếp hạng & Ủng hộ (`Leaderboard.razor`, `Donate.razor`):**
  - Chuẩn hóa chuỗi nội suy `@($"{...} lượt ủng hộ")` để tránh mất khoảng trắng giữa số lượng và chữ `"lượt ủng hộ"`.
- **Responsive Mobile cho Admin Console (`Admin.razor.css`, `AdminAiUsageSection.razor.css`, `AdminTrafficSection.razor.css`, `AdminDonationSettingsSection.razor.css`):**
  - Bổ sung `min-width: 0; max-width: 100%;` cho các cột grid trong `.admin-workspace`, `.usage-split`, `.donation-admin-layout` và chuẩn hóa `.table-responsive` / `.table-scroll` (`overflow-x: auto; -webkit-overflow-scrolling: touch;`), loại bỏ tràn ngang trên màn hình mobile (`393px` / `412px`).
- **Định dạng `using` cho CI (`AuthEndpoints.cs`):**
  - Sắp xếp lại thứ tự `using Errify.Identity.Application.Abstractions;` theo bảng chữ cái để vượt qua kiểm tra `dotnet format Errify.sln --verify-no-changes`.

### Verified (Kiểm chứng)
- Chạy `dotnet format Errify.sln --verify-no-changes --no-restore` trong container `mcr.microsoft.com/dotnet/sdk:8.0`: **Đạt** (0 lỗi định dạng).
- Chạy `dotnet test tests/Errify.Tests/Errify.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName!~Errify.Tests.Integration' --nologo` trong container `mcr.microsoft.com/dotnet/sdk:8.0`: **297/297 Passed** (Failed: 0, Skipped: 0; 10 integration test dùng Testcontainers được lọc tách riêng do môi trường SDK container không gắn Docker socket).

## [Feat & Fix - Audio Volume, Analytics Query, Ẩn Mã Tra Cứu, OTP Admin & Password Toggle] - 2026-12-03

### Fixed (Sửa lỗi)
- **Lưu trữ âm thanh Dictation bền vững qua các lần deploy (`docker-compose.prod.yml`):**
  - Bổ sung named volume `dictation_audio` gắn vào `/var/errify/dictation-audio` trên service `backend-api` kèm biến môi trường `DictationStorage__RootPath: "/var/errify/dictation-audio"`, khắc phục lỗi `404 Not Found` khi container `errify-api` được recreate.
- **Lỗi `Internal Server Error` ở Lượng truy cập Admin (`VisitorStatsRepository.cs`):**
  - Refactor `GetDailyAsync` tách projection sang anonymous type dùng `g.Sum(x => x.IsAuthenticated ? 1 : 0)` và `OrderBy(x => x.Day)` trước `ToListAsync()`, loại bỏ lỗi EF Core 8 LINQ translation với `g.Count(predicate)` trên `GroupBy`.
- **Ẩn Mã tra cứu trên giao diện lỗi (`ProblemAlert.razor`):**
  - Gỡ bỏ dòng hiển thị `Mã tra cứu: @Problem.CorrelationId` khỏi component `ProblemAlert` (vẫn giữ `CorrelationId` trên log backend/Seq).

### Added (Tính năng mới)
- **Công tắc Admin bật/tắt xác thực Email OTP & cấu hình tài khoản gửi email SMTP:**
  - Thêm entity `IdentityAuthSettings`, migration `20261203000001_AddIdentityAuthSettings`, provider `CachedIdentitySettingsProvider`, mã hóa mật khẩu SMTP (`AesIdentitySecretProtector`), và dịch vụ gửi OTP 6 chữ số qua SMTP (`SmtpEmailVerificationNotifier`).
  - Thêm API quản trị `GET/PUT /api/v1/admin/auth-settings`, `POST /api/v1/admin/auth-settings/test-email`, và API xác thực `POST /api/v1/auth/resend-otp`, `GET /api/v1/auth/verification-policy`.
  - Thêm tab **Xác thực OTP & Email** (`AdminAuthSettingsSection.razor`) trong Admin Console để bật/tắt yêu cầu OTP và cấu hình/test tài khoản SMTP.
- **Màn hình chờ OTP khóa thao tác cho tài khoản chưa xác thực:**
  - Thêm trang `/verify-email` (`VerifyEmail.razor`) nhập mã OTP 6 chữ số, gửi lại OTP (cooldown 60s), và đăng xuất.
  - Cập nhật `MainLayout.razor` & `CookieAuthenticationStateProvider.cs` để tự động khóa toàn bộ sidebar/topbar/chức năng và điều hướng tài khoản đang chờ xác thực OTP sang `/verify-email`.
  - Thêm `EmailVerificationGateMiddleware` trên API chặn các endpoint nghiệp vụ (HTTP `403 Identity.EmailNotVerified`) với tài khoản chưa xác thực khi chính sách OTP đang bật.
- **Nút hiện/ẩn mật khẩu trên toàn bộ ô nhập mật khẩu (`PasswordField.razor`):**
  - Áp dụng đồng bộ cho `Login.razor`, `Register.razor`, `AccountSettings.razor`, `AuthPromptModal.razor`, và `AdminAuthSettingsSection.razor`.

### Verified (Kiểm chứng)
- `dotnet build Errify.sln -c Release` & `dotnet test tests/Errify.Tests/Errify.Tests.csproj -c Release --filter "FullyQualifiedName!~Errify.Tests.Integration"` trong container `mcr.microsoft.com/dotnet/sdk:8.0`: **PASS** (`297/297` unit tests passed, 0 failed, 0 skipped; 10 integration tests Testcontainers không chạy trong container do không có Docker socket).
- `docker compose -f docker-compose.prod.yml config -q` (với biến môi trường giả lập): **PASS** (`COMPOSE_SYNTAX_OK`, exit code 0).

## [Fix - Traefik Rate-Limit & Cloudflare Real IP] - 2026-12-03

### Fixed (Sửa lỗi)
- **Định danh IP thực của client và nới ngưỡng burst cho Blazor cold cache (`infra/traefik/dynamic/middlewares.yml`):**
  - Bổ sung `sourceCriterion.requestHeaderName: CF-Connecting-IP` cho cả `rate-limit-global` và `rate-limit-auth` để Traefik tách bucket rate-limit theo IP thật từ Cloudflare thay vì đếm gộp theo IP container `errify-cloudflared`.
  - Cập nhật `rate-limit-global` lên `average: 120`, `burst: 200`, `period: 1m` để đáp ứng đợt tải đồng thời các file `_framework/*` của Blazor ở lần truy cập đầu tiên.
- **Siết chặt tin cậy `forwardedHeaders` trên Traefik (`docker-compose.prod.yml`):**
  - Thay `forwardedHeaders.insecure=true` bằng `forwardedHeaders.trustedIPs=127.0.0.1/32,10.0.0.0/8,172.16.0.0/12,192.168.0.0/16` trên cả hai entrypoint nội bộ `web` (`:80`) và `tunnel` (`:8081`), giữ nguyên mô hình Zero-Trust không mở port ra host VPS.

### Verified (Kiểm chứng)
- `docker compose -f docker-compose.prod.yml config -q` (với biến môi trường giả lập): **PASS** (`COMPOSE_SYNTAX_OK`, exit code 0).
- Nạp thử `infra/traefik/dynamic/middlewares.yml` bằng container `traefik:v3.6` (`--providers.file.directory=/etc/traefik/dynamic --ping=true`) và chạy `traefik healthcheck --ping`: **PASS** (`OK: http://:8080/ping`, xác nhận nạp đủ `rate-limit-global` và `rate-limit-auth` với `sourceCriterion.requestHeaderName: CF-Connecting-IP`).

## [Fix - Traefik Entrypoint HTTP cho Cloudflare Named Tunnel] - 2026-12-03

### Fixed (Sửa lỗi)
- **Khắc phục lỗi vòng lặp redirect 301 và ACME rate-limit trên Traefik (`docker-compose.prod.yml`):**
  - Bỏ HTTP-to-HTTPS redirect trên entrypoint `web` (`:80`) và bật `--entrypoints.web.forwardedHeaders.insecure=true` để khớp với cấu hình `http://traefik:80` từ Cloudflare Named Tunnel (`cloudflared`), đồng thời cho tất cả các router (`backend-api`, `frontend-blazor`, `seq`, `prometheus`) lắng nghe trên cả `entrypoints=web,tunnel`.
  - Gỡ bỏ `letsencrypt` ACME resolver và `ports` 80/443 trên `traefik` theo mô hình Zero-Trust Named Tunnel (TLS termination do Cloudflare Edge đảm nhiệm), loại bỏ lỗi `tls-alpn-01` và Let's Encrypt rate-limit khi khởi động.
- **Cải thiện log chẩn đoán healthcheck (`deploy.sh`):**
  - Hiển thị mã HTTP cuối cùng (`last HTTP status`) khi `wait_for_public_http_200` hết thời gian chờ.

### Verified (Kiểm chứng)
- `docker compose -f docker-compose.prod.yml config -q` (với biến môi trường giả lập): **PASS** (exit code 0).
- `bash -n deploy.sh`: **PASS** (exit code 0).

## [Feat - Cloudflare Named Tunnel & GitHub Actions CD] - 2026-12-03

### Changed (Thay đổi hạ tầng)
- **Cloudflare Named Tunnel (`docker-compose.prod.yml`):**
  - Chuyển service `cloudflared` sang image `cloudflare/cloudflared:latest`, bỏ `profiles: ["tunnel"]`, chạy `tunnel --no-autoupdate run --token ${CLOUDFLARE_TUNNEL_TOKEN}` trên network nội bộ `errify-edge` (`depends_on: [traefik]`), không mở port ra host VPS.
  - Mở rộng Traefik `tunnel` entrypoint routers cho cả `API_DOMAIN`, `SEQ_DOMAIN`, và `PROMETHEUS_DOMAIN` bên cạnh `APP_DOMAIN` (kèm middleware `tunnel-proto-https@file` và basic auth cho Seq/Prometheus).
- **GitHub Actions CD (`.github/workflows/cd.yml`):**
  - Kiểm tra và truyền 5 secrets (`APP_DOMAIN`, `API_DOMAIN`, `SEQ_DOMAIN`, `PROMETHEUS_DOMAIN`, `CLOUDFLARE_TUNNEL_TOKEN`) vào phiên SSH deploy trên VPS.
  - Tự động tạo/cập nhật quyền `chmod 600 .env.prod`, kiểm tra non-empty và upsert an toàn 5 biến vào `.env.prod` trước khi gọi `./deploy.sh` (không log giá trị secrets ra stdout).
- **Script Deploy & Template (`deploy.sh`, `.env.prod.example`):**
  - Bổ sung `CLOUDFLARE_TUNNEL_TOKEN` vào `.env.prod.example` và danh sách biến bắt buộc trong `deploy.sh`.
  - Loại bỏ phụ thuộc Quick Tunnel (`start-cloudflare-tunnel.sh`) trong luồng deploy chính thức, luôn khởi chạy/cập nhật `cloudflared` cùng `traefik` và `prometheus`, đồng thời kiểm tra HTTP 200 tới `https://${APP_DOMAIN}/health` và `https://${APP_DOMAIN}/`.

### Verified (Kiểm chứng)
- `docker compose -f docker-compose.prod.yml config -q` (với biến môi trường giả lập): **PASS** (exit code 0).
- `bash -n deploy.sh`: **PASS** (exit code 0).

## [Fix - DictationDbContext Ignore DomainEvents] - 2026-12-02

### Fixed (Sửa lỗi)
- **Bỏ qua thuộc tính `DomainEvents` trên `DictationPack` ([DictationDbContext.cs](file:///d:/Learn/Errify/src/Modules/Dictation/Errify.Dictation.Infrastructure/Persistence/DictationDbContext.cs)):**
  - Bổ sung `builder.Ignore(static p => p.DomainEvents);` trong `OnModelCreating` của `DictationDbContext` (vì `DictationPack` kế thừa `AggregateRoot`), khắc phục lỗi EF Core `The entity type 'DomainEvent' requires a primary key to be defined` khiến 10 Integration tests và E2E tests bị lỗi khi khởi tạo API host/migrate database.
- **Bổ sung Unit Test bảo vệ mô hình EF Core ([DictationDbContextModelTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Dictation/DictationDbContextModelTests.cs)):**
  - Thêm test xác minh `DictationDbContext` xây dựng model Npgsql thành công và không ánh xạ `DomainEvent` thành entity.

### Verified (Kiểm chứng)
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-restore --disable-build-servers -m:1 --filter "Category=Unit"`: **PASS** (297/297 passed, 0 failed, 0 skipped).
- Integration test (`NotificationsApiAndOutboxTests`) chưa chạy được tại máy cục bộ do Docker chưa khởi động (`Docker is either not running or misconfigured`).

## [Fix - Imports Ordering Formatting] - 2026-12-02

### Fixed (Sửa lỗi)
- **Sắp xếp thứ tự `using` theo quy chuẩn `dotnet format` ([Program.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Program.cs), [DictationBunitTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Web/DictationBunitTests.cs)):**
  - Di chuyển các chỉ thị `using Errify.Dictation.*` xuống sau `using Errify.Api.*` theo đúng thứ tự bảng chữ cái trong `Program.cs`.
  - Di chuyển alias `using DictationPage = Errify.Web.Components.Pages.Dictation;` xuống sau các `using` namespace thông thường trong `DictationBunitTests.cs`.

### Verified (Kiểm chứng)
- `dotnet format style Errify.sln --no-restore --verify-no-changes --include src/Host/Errify.Api/Program.cs tests/Errify.Tests/Unit/Web/DictationBunitTests.cs`: **PASS** (exit code 0).
- `dotnet build Errify.sln --no-restore -m:1 /nr:false -v:m`: **PASS** (0 Warning, 0 Error).
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build --filter "Category=Unit" -nologo`: **295/296 PASS** (1 test `AiTutorChatBunitTests` timeout 1s khi chạy toàn bộ suite; chạy riêng `AiTutorChatBunitTests` đạt **5/5 PASS**).

## [Feat - Glassmorphism Indigo UI/UX Redesign] - 2026-12-02

### Changed (Thay đổi giao diện)
- **Hệ thống Design Tokens Glassmorphism Indigo ([app.css](file:///d:/Learn/Errify/src/Host/Errify.Web/wwwroot/app.css)):**
  - Định nghĩa bộ biến CSS chuẩn hoá (`--brand: #4338CA`, `--brand-dark: #3730A3`, `--brand-btn: #4F46E5`, `--brand-light: #A5B4FC`, `--brand-tint: #E0E7FF`, `--ink: #1E1B4B`, `--glass-bg`, `--glass-border`, `--radius-lg: 20px`, `--blur: 12px`) và chuẩn bị sẵn token cho chế độ tối (`[data-theme="dark"]`).
  - Áp dụng nền lưới gradient chàm dịu mắt (mesh gradient), hiệu ứng kính mờ (`backdrop-filter: blur(12px)`) cho `.errify-card`, nút bấm chàm (`.errify-btn-primary`, `.errify-btn-secondary`), ô nhập liệu (`.errify-input`) và badge.
- **Khung Layout & Thanh điều hướng ([MainLayout.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/MainLayout.razor.css), [NavMenu.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/NavMenu.razor.css), [UserSearchBar.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/UserSearchBar.razor.css), [NotificationBell.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/NotificationBell.razor.css), [UserAccountMenu.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/UserAccountMenu.razor.css)):**
  - Đồng bộ sidebar, topbar và các dropdown tìm kiếm/thông báo/tài khoản theo phong cách kính mờ; thêm vạch chỉ báo màu chàm ở cạnh trái mục menu đang chọn.
- **Bảng điều khiển & Luồng Luyện tập ([Home.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Home.razor), [Home.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Home.razor.css), [Practice.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Practice.razor.css), [HighlightedExplanation.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/HighlightedExplanation.razor.css)):**
  - Làm nổi bật thẻ XP (số lớn, thanh tiến trình chàm có phát sáng nhẹ) và Streak; thiết kế lại trạng thái trống của "Top lỗi sai cần ưu tiên" với biểu tượng minh họa và nút kêu gọi hành động "Luyện tập ngay".
  - Nâng cấp các hàng đáp án luyện tập lớn dễ bấm trên di động, huy hiệu phím tắt `1–4` đổi màu theo trạng thái chọn/đúng/sai, cùng hộp giải thích kính mờ và highlight từ khóa chàm.
- **Kho thẻ & Các trang phụ ([MyCards.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/MyCards.razor.css), [Leaderboard.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Leaderboard.razor.css), [Profile.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Profile.razor.css), [Contribute.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Contribute.razor.css), [Feedback.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Feedback.razor.css), [AccountSettings.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/AccountSettings.razor.css), [Donate.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Donate.razor.css)):**
  - Áp dụng thẻ kính mờ, bộ lọc dạng pill và thanh trạng thái cho Kho thẻ; làm dịu rõ ràng các thẻ chưa mở khóa; thay thế toàn bộ màu teal/nền phẳng cũ trên Bảng xếp hạng, Hồ sơ, Đóng góp, Góp ý, Cài đặt và Ủng hộ sang hệ màu chàm thống nhất.

### Verified (Kiểm chứng)
- `dotnet build tests/Errify.Tests/Errify.Tests.csproj --no-restore -m:1 /nr:false -v:m`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build --filter "Category=Unit" -nologo`: **PASS 296/296** (0 Failed, 0 Skipped).

## [Docs - Git Workflow Checkout Main Rule] - 2026-12-02

### Changed (Thay đổi)
- **[AGENTS.md](file:///d:/Learn/Errify/AGENTS.md):** Bổ sung quy tắc bắt buộc ở Mục 4: trước khi bắt đầu bất kỳ task/tính năng mới nào, agent phải `git checkout` về nhánh chính (`main` hoặc `master` theo `origin/HEAD`), chạy `git pull` để lấy mã nguồn mới nhất rồi mới tạo nhánh mới (`git checkout -b <type>/<short-name>`).

### Verified (Kiểm chứng)
- Đã kiểm tra trạng thái nhánh trên repo (`origin/HEAD -> origin/master`), đồng bộ `master` mới nhất và tách nhánh `docs/git-workflow-checkout-rule` để thực hiện thay đổi.

## [Feat - Dictation Listening & ZIP Pack Import] - 2026-12-02

### Added (Tính năng mới)
- **Module mới `Errify.Dictation` (`Domain`, `Application`, `Contracts`, `Infrastructure`):**
  - Bổ sung các entity `DictationPack`, `DictationItem`, `DictationAttempt`, `DictationDbContext` (schema `dictation`), Migration `20261202000001_InitialDictation`, và `LocalDictationAudioStorage` để lưu và stream tệp âm thanh an toàn.
  - Bổ sung [ZipDictationPackParser.cs](file:///d:/Learn/Errify/src/Modules/Dictation/Errify.Dictation.Application/Services/ZipDictationPackParser.cs): hỗ trợ Admin tải lên tệp `.zip` chứa các đoạn audio (`.mp3`, `.wav`, `.ogg`, `.m4a`) và đáp án chuẩn theo `manifest.json`, `answers.csv`, hoặc ghép cặp `<stem>.<ext>` + `<stem>.txt`, kèm kiểm tra chống Zip Slip và sinh file ZIP mẫu.
  - Bổ sung [DictationDiffEvaluator.cs](file:///d:/Learn/Errify/src/Modules/Dictation/Errify.Dictation.Application/Services/DictationDiffEvaluator.cs): thuật toán đối chiếu LCS cấp độ từng từ giúp phân loại và highlight chính xác phần đúng, nhập sai, nhập thừa hoặc còn thiếu.
- **API & BFF Audio Proxy:**
  - Thêm [DictationEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/DictationEndpoints.cs) với các endpoint Admin (`/api/v1/admin/dictation/...` gồm import ZIP, tải ZIP mẫu, ẩn/hiện, xóa) và người học (`/api/v1/dictation/...` gồm danh sách bộ đề, chi tiết đoạn nghe không lộ đáp án, stream audio có `Range`, và nộp bài chấm điểm).
  - Mở rộng [BffAudioEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Web/Services/Audio/BffAudioEndpoints.cs) thêm `GET /bff/audio/dictation/{itemId}` để phát audio mượt qua BFF.
- **Giao diện Blazor Người học & Admin:**
  - Thêm trang [Dictation.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Dictation.razor) và [dictationAudio.js](file:///d:/Learn/Errify/src/Host/Errify.Web/wwwroot/js/dictationAudio.js) hỗ trợ đổi tốc độ phát `0.5x`, `0.75x`, `1x`, khóa ô nhập nội dung khi tốc độ khác `1x` (giữ nguyên nội dung đã gõ) và highlight trực quan từng phần nhập sai/thiếu/thừa.
  - Thêm tab quản trị [AdminDictationSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminDictationSection.razor) vào [Admin.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Admin.razor) và mục `Nghe & Chép` vào [NavMenu.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/NavMenu.razor).

### Verified (Kiểm chứng)
- `dotnet build tests/Errify.Tests/Errify.Tests.csproj --no-restore -m:1 /nr:false -v:m`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build --filter "Category=Unit" -nologo`: **PASS 296/296** (0 Failed, 0 Skipped; bao gồm 8 bài test mới trong `DictationDiffEvaluatorTests`, `ZipDictationPackParserTests`, `DictationBunitTests` và `CleanArchitectureTests` đã bổ sung module `Dictation`).

## [Fix - Login Redirect Guard & UI Heading Focus] - 2026-12-02

### Fixed (Sửa lỗi)
- **Chặn truy cập `/login`, `/register` khi đã đăng nhập & sửa chuyển hướng sau đăng nhập:**
  - Cập nhật [Login.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Login.razor): kiểm tra `AuthenticationStateProvider` khi khởi tạo để tự động điều hướng về `/` (`replace: true`) nếu người dùng đã đăng nhập; bọc form đăng nhập trong `<AuthorizeView>` để không hiển thị form khi đã xác thực; trong `HandleLoginAsync` chuyển sang trạng thái đang chuyển hướng và gọi `NavigationManager.NavigateTo("/", forceLoad: true)` trực tiếp để tránh nháy menu đã đăng nhập ngay trên `/login`.
  - Cập nhật [Register.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Register.razor): tự động điều hướng về `/` nếu đã đăng nhập và bọc form bằng `<AuthorizeView>`.
  - Cập nhật [AuthPromptModal.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/AuthPromptModal.razor): chuẩn hóa `targetUrl` sau khi đăng nhập thành công qua modal để không tải lại `/login` hoặc `/register` mà chuyển về `/`.
- **Loại bỏ lỗi tự động focus vào tiêu đề lớn (`<h1>`) khi F5 / điều hướng:**
  - Loại bỏ `<FocusOnNavigate RouteData="routeData" Selector="h1" />` trong [Routes.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Routes.razor).
  - Bổ sung quy tắc CSS trong [app.css](file:///d:/Learn/Errify/src/Host/Errify.Web/wwwroot/app.css) để ẩn viền focus ngoài ý muốn trên `h1`, `h2`, `h3` và `[tabindex="-1"]`, vẫn giữ nguyên `:focus-visible` cho các phần tử tương tác.

### Verified (Kiểm chứng)
- `dotnet build tests/Errify.Tests/Errify.Tests.csproj --no-restore -m:1 /nr:false -v:m`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build --filter "Category=Unit" -nologo`: **PASS 283/283** (0 Failed, 0 Skipped).
## [Fix & Feature - Audio TTS Playback Repair & Admin TTS Tester] - 2026-12-01

### Fixed (Sửa lỗi phát âm thanh TTS)
- **BFF Audio Proxy trên `Errify.Web`:** Tạo [BffAudioEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Web/Services/Audio/BffAudioEndpoints.cs) và đăng ký `GET /bff/audio/tts` trong [Program.cs](file:///d:/Learn/Errify/src/Host/Errify.Web/Program.cs) chuyển tiếp cookie xác thực và `If-None-Match` sang `Errify.Api`, khắc phục lỗi 404/HTML fallback khi web và API chạy khác host/port (dev `:5001` vs `:5000`, prod `APP_DOMAIN` vs `API_DOMAIN`).
- **Sửa lỗi đồng bộ DOM & Fallback trình duyệt:** Cập nhật [TtsPlayer.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/TtsPlayer.razor) trỏ về `/bff/audio/tts` và truyền URL trực tiếp vào `errifyAudio.play(element, url)` trong [tutorAudio.js](file:///d:/Learn/Errify/src/Host/Errify.Web/wwwroot/js/tutorAudio.js) (có gọi `element.load()`, kiểm tra `readyState`, và fallback Web Speech API `window.speechSynthesis` cho giao diện học viên khi provider không hỗ trợ `/audio/speech`).
- **Fake AI Audio hợp lệ:** Nâng cấp [FakeAiAudioGenerator.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Infrastructure/AI/FakeAiAudioGenerator.cs) sinh file PCM WAV 16-bit mono hợp lệ (âm báo 2 nốt nhạc quyết định theo hash) và nhận diện `audio/wav` vs `audio/mpeg` trong [AudioKeyHasher.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Application/Audio/AudioKeyHasher.cs) & [SynthesizeSpeechQuery.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Application/Queries/SynthesizeSpeech/SynthesizeSpeechQuery.cs).
- **Cô lập Cache Redis/ETag & Bắt lỗi Provider chi tiết:** Bổ sung `ComputeScopedKey` (`tts:v2:...`) phân biệt chế độ Fake/Real, Provider và `TtsModel` tại [CachedAiAudioGenerator.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Infrastructure/AI/CachedAiAudioGenerator.cs) và [AudioEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/AudioEndpoints.cs); trích xuất chi tiết lỗi HTTP từ provider qua [AiAudioSynthesisException.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Application/Audio/AiAudioSynthesisException.cs) và [OpenAiAudioGenerator.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Infrastructure/AI/OpenAiAudioGenerator.cs).

### Added (Bổ sung kiểm thử phát âm thanh trên Admin)
- **Backend API kiểm thử TTS:** Thêm [TestAiTtsCommand.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Application/Commands/TestAiTts/TestAiTtsCommand.cs), `AiTtsTestResultDto` trong [AdminAiSettingsModels.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Application/Models/AdminAiSettingsModels.cs), `TestTtsAsync` trong [OpenAiProviderDiagnosticClient.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Infrastructure/AI/OpenAiProviderDiagnosticClient.cs) và endpoint `POST /api/v1/admin/ai-settings/test-tts` tại [AdminAiSettingsEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/AdminAiSettingsEndpoints.cs).
- **Giao diện kiểm thử TTS trong Admin:** Bổ sung khối **Kiểm thử phát âm thanh (TTS)** ngay tại [AdminAiSettingsSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminAiSettingsSection.razor) và [AdminAiSettingsSection.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminAiSettingsSection.razor.css) (câu mẫu nhanh, chọn giọng đọc, phát thử theo cấu hình đang nhập kèm chẩn đoán & trình phát `<audio controls>`, kiểm thử nút loa BFF thực tế và nút thử giọng trình duyệt).

### Verified (Kiểm chứng)
- `dotnet build Errify.sln --no-restore /p:UseSharedCompilation=false -m:1`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build --filter "Category=Unit"`: **PASS 288/288** (0 Failed, 0 Skipped; gồm 5 bài test mới trong [AiAudioTtsTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/AIIntegration/AiAudioTtsTests.cs), [TtsPlayerBunitTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Web/TtsPlayerBunitTests.cs) và [AdminConsoleBunitTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Web/AdminConsoleBunitTests.cs)).

## [Fix - E2E GoldenPath Dismiss Card Unlock Modal] - 2026-12-01

### Fixed (Sửa lỗi)
- Cập nhật [GoldenPathJourneyTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests.E2E/GoldenPathJourneyTests.cs) bổ sung bước `DismissCardUnlockModalsIfPresentAsync` đóng hộp thoại nhận thẻ lần đầu (`CardUnlockModal` / `.unlock-backdrop`) sau khi nộp đáp án đúng ở câu 2 và câu 3 trước khi bấm chuyển câu tiếp theo hoặc xem tổng kết.

### Verified (Kiểm chứng)
- `dotnet format Errify.sln --verify-no-changes --no-restore --include tests/Errify.Tests.E2E/GoldenPathJourneyTests.cs`: **PASS** (0 lỗi định dạng ngoài khác biệt CRLF/LF cục bộ trên Windows).
- `dotnet build Errify.sln -c Release -nologo -clp:ErrorsOnly`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj -c Release --no-build --filter "Category=Unit" -nologo`: **PASS 283/283** (0 Failed, 0 Skipped).

## [Fix - Code Formatting in AdminAiUsageEndpoints] - 2026-12-01

### Fixed (Sửa lỗi)
- Sắp xếp lại thứ tự chỉ thị `using` trong [AdminAiUsageEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/AdminAiUsageEndpoints.cs) để vượt qua bước kiểm tra `Verify code formatting` (`dotnet format Errify.sln --verify-no-changes`) trên CI.

### Verified (Kiểm chứng)
- `dotnet format Errify.sln --verify-no-changes --no-restore`: **PASS** (0 lỗi định dạng ngoài khác biệt CRLF/LF cục bộ trên Windows).
- `dotnet build Errify.sln -c Release -nologo -clp:ErrorsOnly`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj -c Release --no-build --filter "Category=Unit" -nologo`: **PASS 283/283** (0 Failed, 0 Skipped).

## [Feature - Vocabulary & Grammar Knowledge Cards, Guest Mode & Highlighted Explanations] - 2026-12-01

### Added & Changed (Bổ sung & Cải tiến)
- **Thẻ Từ vựng & Ngữ pháp + Đếm số lượng thẻ nhận trùng (`src/Modules/Gamification/*`):**
  - Mở rộng [CardDefinition.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Domain/Entities/CardDefinition.cs) với `CardUnlockRuleType.ErrorPatternMastery`, mã kiến thức liên kết (`RelatedErrorPatternCode`), tóm tắt kiến thức (`KnowledgeSummary`), ví dụ sai/đúng (`ExampleIncorrect`, `ExampleCorrect`) và mẹo ghi nhớ (`StudyTipVi`).
  - Mở rộng [UserCard.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Domain/Entities/UserCard.cs) thêm `Quantity`, `LastAwardedAtUtc` và hành vi `IncrementQuantity`, kèm EF Core migration [20261201000001_AddKnowledgeCardsAndQuantity.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Infrastructure/Persistence/Migrations/20261201000001_AddKnowledgeCardsAndQuantity.cs).
  - Bổ sung 16 thẻ kiến thức Từ vựng (6) & Ngữ pháp (10) vào [CardAwardService.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Application/Services/CardAwardService.cs), cơ chế đồng bộ danh mục thiếu (`EnsureCatalogSyncedAsync`), `AwardForErrorPatternsAsync` (phân biệt nhận lần đầu `IsFirstTime = true` và nhận trùng `IsFirstTime = false`), contract [ICardAwardGateway.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Contracts/ICardAwardGateway.cs), [GetCardCatalogQuery.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Application/Queries/GetCardCatalog/GetCardCatalogQuery.cs) và [GetCardDetailQuery.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Application/Queries/GetCardDetail/GetCardDetailQuery.cs).
- **Luyện tập theo thẻ không tăng số lượng thẻ (`src/Modules/Learning/*`):**
  - Thêm [LearningSessionMode.cs](file:///d:/Learn/Errify/src/Modules/Learning/Errify.Learning.Domain/Enums/LearningSessionMode.cs) (`Standard`, `CardPractice`), cập nhật [LearningSession.cs](file:///d:/Learn/Errify/src/Modules/Learning/Errify.Learning.Domain/Entities/LearningSession.cs) cùng migration [20261201000001_AddSessionModeAndCardContext.cs](file:///d:/Learn/Errify/src/Modules/Learning/Errify.Learning.Infrastructure/Persistence/Migrations/20261201000001_AddSessionModeAndCardContext.cs).
  - Cập nhật [StartSessionCommand.cs](file:///d:/Learn/Errify/src/Modules/Learning/Errify.Learning.Application/Commands/StartSession/StartSessionCommand.cs) hỗ trợ lấy câu hỏi theo `ErrorPatternCode` và [SubmitAnswerCommand.cs](file:///d:/Learn/Errify/src/Modules/Learning/Errify.Learning.Application/Commands/SubmitAnswer/SubmitAnswerCommand.cs) chỉ trao thẻ khi trả lời đúng trong chế độ `Standard` (tuyệt đối không tăng số lượng thẻ khi `Mode == CardPractice`).
- **API Chế độ Khách (giới hạn 3 lượt) & Thẻ công khai (`src/Host/Errify.Api`):**
  - Thêm [GuestPracticeQuotaStore.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Infrastructure/GuestPracticeQuotaStore.cs) và [GuestLearningEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/GuestLearningEndpoints.cs) (`/api/v1/learning/guest/quota`, `/questions`, `/evaluate`) giới hạn đúng 3 lượt luyện tập miễn phí phía máy chủ kèm rate limit.
  - Bổ sung endpoint công khai `GET /api/v1/gamification/cards` và `GET /api/v1/gamification/cards/{cardId}` trong [GamificationEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/GamificationEndpoints.cs).
- **Giao diện Hiệu ứng nhận thẻ, Chi tiết thẻ, Highlight giải thích lỗi sai & Chế độ Khách (`src/Host/Errify.Web`):**
  - Tạo [CardUnlockModal.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/CardUnlockModal.razor) (hiệu ứng lật thẻ 3D chỉ hiển thị khi nhận lần đầu) và [CardDuplicateToast.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/CardDuplicateToast.razor) (thông báo nhỏ kèm số lượng `×N` từ lần nhận trùng thứ 2 trở đi).
  - Tạo trang chi tiết thẻ [CardDetail.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/CardDetail.razor) (`/cards/{CardId}`) cho phép đọc kiến thức trọng tâm, ví dụ sai/đúng, mẹo ghi nhớ và bấm luyện tập nội dung liên quan (không tăng số lượng thẻ); cập nhật [MyCards.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/MyCards.razor) mở xem trước cho khách và hiển thị badge số lượng `×N`.
  - Tạo [ExplanationHighlightRenderer.cs](file:///d:/Learn/Errify/src/Host/Errify.Web/Services/Markdown/ExplanationHighlightRenderer.cs) và [HighlightedExplanation.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/HighlightedExplanation.razor) làm nổi bật tự động công thức ngữ pháp, từ/cụm từ trích dẫn, từ khóa đúng/sai/lưu ý và nhấn mạnh rõ ràng (an toàn XSS), tích hợp vào [Practice.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Practice.razor), [CardDetail.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/CardDetail.razor) và đồng bộ CSS [AiTutorChat.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/AiTutorChat.razor.css).
  - Tạo [AuthPromptService.cs](file:///d:/Learn/Errify/src/Host/Errify.Web/Services/Auth/AuthPromptService.cs) và [AuthPromptModal.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/AuthPromptModal.razor) gắn tại [MainLayout.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/MainLayout.razor); mở chế độ khách trên [Practice.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Practice.razor), [NavMenu.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/NavMenu.razor), [Home.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Home.razor) và chặn AI Tutor / [TtsPlayer.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/TtsPlayer.razor) / [MicButton.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/MicButton.razor) bằng modal đăng nhập/đăng ký.
- **Kiểm thử tự động (`tests/Errify.Tests`):**
  - Bổ sung [KnowledgeCardAwardTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Gamification/KnowledgeCardAwardTests.cs), [CardPracticeSessionTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Learning/CardPracticeSessionTests.cs), [GuestPracticeAndAuthGuardTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Guest/GuestPracticeAndAuthGuardTests.cs) và [ExplanationHighlightRendererTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Web/ExplanationHighlightRendererTests.cs).

### Verified (Kiểm chứng)
- `dotnet build Errify.sln -c Release -nologo -clp:ErrorsOnly`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj -c Release --no-build --filter "Category=Unit" -nologo`: **PASS 283/283** (0 Failed, 0 Skipped).

## [Feature - Admin Traffic Analytics, AI Cost Controls & User Rate Limits] - 2026-12-01

### Added & Changed (Bổ sung & Cải tiến)
- **Module mới `Analytics` theo dõi lượng truy cập web (`src/Modules/Analytics/*`):**
  - Thêm 4 tầng Clean Architecture (`Domain`, `Application`, `Contracts`, `Infrastructure`) với thực thể [VisitorDaily.cs](file:///d:/Learn/Errify/src/Modules/Analytics/Errify.Analytics.Domain/Entities/VisitorDaily.cs), schema `analytics`, migration [20261129000001_InitialAnalytics.cs](file:///d:/Learn/Errify/src/Modules/Analytics/Errify.Analytics.Infrastructure/Persistence/Migrations/20261129000001_InitialAnalytics.cs) và dịch vụ dọn dữ liệu quá 90 ngày [VisitorRetentionService.cs](file:///d:/Learn/Errify/src/Modules/Analytics/Errify.Analytics.Infrastructure/VisitorRetentionService.cs).
  - Thêm `RecordVisitCommand` và `GetVisitorStatsQuery` thống kê khách duy nhất theo ngày, 7 ngày, toàn kỳ, lượt xem trang và tỷ lệ đăng nhập (không lưu địa chỉ IP).
  - Bổ sung [AnalyticsEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/AnalyticsEndpoints.cs) (`POST /api/v1/analytics/visits` có rate limit theo IP và `GET /api/v1/admin/analytics/visitors` chỉ dành cho Admin) cùng [VisitTrackingMiddleware.cs](file:///d:/Learn/Errify/src/Host/Errify.Web/Services/Analytics/VisitTrackingMiddleware.cs) trên `Errify.Web` dùng cookie ẩn danh `errify_vid` gửi nền về API.
- **Chi phí gọi API AI & hạn mức theo người dùng (`src/Modules/AIIntegration/*`, `Errify.Api`):**
  - Thêm thực thể [AiUsagePolicy.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Domain/Entities/AiUsagePolicy.cs) (đơn giá USD cho Chat input/output, TTS, STT, ngân sách tháng, chế độ `Block`/`WarnOnly`, hạn mức mặc định theo cửa sổ trượt phút và miễn trừ Admin), [AiUserLimitOverride.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Domain/Entities/AiUserLimitOverride.cs) (ngoại lệ theo từng người dùng) và [AiUsageLog.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Domain/Entities/AiUsageLog.cs), kèm migration [20261129000001_AddAiUsageControls.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Infrastructure/Persistence/Migrations/20261129000001_AddAiUsageControls.cs).
  - Xây dựng [AiUsageGuard.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Application/Usage/AiUsageGuard.cs), [MeteredAiClients.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Infrastructure/AI/MeteredAiClients.cs) (bọc trong `CachedAiAudioGenerator` để cache hit TTS không trừ lượt), bổ sung `stream_options.include_usage` vào [OpenAiTutorStreamingClient.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Infrastructure/AI/OpenAiTutorStreamingClient.cs) và trích xuất `usage` trong [OpenAiQuestionGenerator.cs](file:///d:/Learn/Errify/src/Modules/AIIntegration/Errify.AIIntegration.Infrastructure/AI/OpenAiQuestionGenerator.cs).
  - Thêm [AiCallContextMiddleware.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Infrastructure/AiCallContextMiddleware.cs), ánh xạ `AiUsageLimitExceededException` sang HTTP `429 Too Many Requests` kèm header `Retry-After` trong [GlobalExceptionHandler.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Infrastructure/GlobalExceptionHandler.cs) và [TutorEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/TutorEndpoints.cs), cùng nhóm endpoint quản trị [AdminAiUsageEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/AdminAiUsageEndpoints.cs).
- **Giao diện quản trị & xử lý lỗi 429 (`Errify.Web`):**
  - Bổ sung 2 mục mới trong [Admin.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Admin.razor): **Lượng truy cập** ([AdminTrafficSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminTrafficSection.razor)) và **Chi phí & Hạn mức AI** ([AdminAiUsageSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminAiUsageSection.razor)), đồng thời thêm 2 thẻ KPI tổng quan trên [AdminOverviewSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminOverviewSection.razor).
  - Cập nhật [ErrifyApiClient.cs](file:///d:/Learn/Errify/src/Host/Errify.Web/Services/Api/ErrifyApiClient.cs) và [AiTutorChat.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/AiTutorChat.razor) hiển thị trực tiếp thông báo tiếng Việt thân thiện khi gặp HTTP 429.
- **Kiểm thử tự động (`tests/Errify.Tests`):**
  - Cập nhật [CleanArchitectureTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Architecture/CleanArchitectureTests.cs) bổ sung module `Analytics`.
  - Bổ sung [AnalyticsModuleTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Analytics/AnalyticsModuleTests.cs) và [AiUsagePolicyAndGuardTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/AIIntegration/AiUsagePolicyAndGuardTests.cs) (tính chi phí, cửa sổ trượt theo `TimeProvider`, ngân sách tháng, miễn trừ Admin, ngoại lệ người dùng, cache hit TTS, và endpoint 403/429).
  - Cập nhật hạn JWT trong 3 tệp test cũ (`AiAudioTtsTests`, `AiSpeechToTextTests`, `AiTutorStreamingTests`) sang động theo `TimeProvider.System` thay vì ngày cố định `2026-12-01`.

### Verified (Kiểm chứng)
- `dotnet build Errify.sln -c Release -nologo`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj -c Release --filter "Category=Unit" -nologo`: **PASS 270/270** (0 Failed, 0 Skipped).

## [Feature - Sample Question Seed (11,400 Validated Questions) & One-Time Admin Import] - 2026-11-28

### Added & Changed (Bổ sung & Cải tiến)
- **Bộ sinh dữ liệu câu hỏi mẫu tất định & 38 tệp JSON nhúng (`tools/Errify.SampleSeedGenerator`, `Errify.QuestionBank`):**
  - Xây dựng công cụ sinh tất định [Errify.SampleSeedGenerator.csproj](file:///d:/Learn/Errify/tools/Errify.SampleSeedGenerator/Errify.SampleSeedGenerator.csproj) (10 nhóm công thức bao phủ đủ 38 mã lỗi trong `StarterTaxonomyV1` × 6 mức CEFR `A1`–`C2` × 50 câu = **11.400 câu hỏi**, A1–A2 gồm 3 phương án, B1–C2 gồm 4 phương án, xáo trộn vị trí đáp án cân bằng không dùng `Random`).
  - Xuất 38 tệp JSON tại `src/Modules/QuestionBank/Errify.QuestionBank.Infrastructure/Seed/SampleQuestions/v1/*.json` (~8,42 MB) và nhúng dạng `EmbeddedResource` qua [EmbeddedSampleQuestionSeedProvider.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Infrastructure/Seed/EmbeddedSampleQuestionSeedProvider.cs).
- **Kiểm định tính đúng & logic trước khi commit (`Errify.QuestionBank.Application`, `Errify.Tests`):**
  - Bổ sung [SampleQuestionSeedValidator.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Application/SampleSeed/SampleQuestionSeedValidator.cs) kiểm tra 10 quy tắc chung (G1–G10, bao gồm bất biến domain qua `Question.Create`) và quy tắc ngữ pháp riêng theo từng loại lỗi trên toàn bộ 11.400 câu.
  - Hoàn tất rà soát thủ công toàn bộ khung câu và mẫu 5% (570 câu trải đều 228 cặp loại lỗi × mức) với 0 câu lỗi.
- **Nhập dữ liệu mẫu chỉ 1 lần trên toàn hệ thống (`Errify.QuestionBank`, `Errify.Api`):**
  - Mở rộng [QuestionSource.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Domain/Enums/QuestionSource.cs) với nguồn mới `SampleSeed = 5` (trạng thái `Approved`).
  - Thêm thực thể [SampleSeedImport.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Domain/Entities/SampleSeedImport.cs), bảng `question_bank.sample_seed_imports` (unique index trên `seed_key`) qua migration [20261128000003_AddSampleSeedImports.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Infrastructure/Persistence/Migrations/20261128000003_AddSampleSeedImports.cs).
  - Thêm [ImportSampleQuestionsCommand.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Application/Commands/ImportSampleQuestions/ImportSampleQuestionsCommand.cs) (nhập theo lô 1.000 câu trong một giao dịch, fail-safe validate trước khi ghi, chống nhập lặp trả 409 Conflict) và [GetSampleSeedStatusQuery.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Application/Queries/GetSampleSeedStatus/GetSampleSeedStatusQuery.cs).
  - Bổ sung 2 endpoint trong [AdminQuestionEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/AdminQuestionEndpoints.cs): `GET /api/v1/admin/questions/sample-seed` và `POST /api/v1/admin/questions/sample-seed/import` (chỉ Admin).
- **Giao diện quản trị (`Errify.Web`):**
  - Bổ sung nút **Nhập dữ liệu mẫu** kèm hộp thoại xác nhận, trạng thái khóa vĩnh viễn sau khi nhập (hiển thị số câu, ngày nhập và email người nhập) cùng tùy chọn lọc nguồn **Dữ liệu mẫu** trong [AdminQuestionsSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminQuestionsSection.razor) và thống kê trong [AdminOverviewSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminOverviewSection.razor).
- **Kiểm thử tự động:** Bổ sung 9 unit test trong [SampleQuestionSeedTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/QuestionBank/SampleQuestionSeedTests.cs) và 2 bUnit test trong [AdminSampleSeedBunitTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Web/AdminSampleSeedBunitTests.cs).
- **Định dạng mã nguồn (CI):** Sắp xếp lại thứ tự `using System.Security.Claims;` trong [AdminQuestionEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/AdminQuestionEndpoints.cs) theo quy chuẩn `dotnet format`.

### Verified (Kiểm chứng)
- `dotnet run --project tools/Errify.SampleSeedGenerator -- --out src/Modules/QuestionBank/Errify.QuestionBank.Infrastructure/Seed/SampleQuestions/v1`: **PASS (11.400 câu hợp lệ, 0 lỗi)**.
- `dotnet format Errify.sln --no-restore --verify-no-changes --include src/Host/Errify.Api/Endpoints/AdminQuestionEndpoints.cs`: **PASS** (và không còn lỗi định dạng ngoài `ENDOFLINE` trên toàn bộ 548 tệp).
- `dotnet build Errify.sln --no-restore --nologo`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "Category=Unit" --no-build --nologo`: **PASS 263/263** (0 Failed, 0 Skipped).

## [Fix & Polish - Unified CSS/Typography, Scrollbar Stability, Cards Filter Fix, Admin Sidebar & Clean Select Labels] - 2026-11-28

### Added & Changed (Bổ sung & Cải tiến)
- **Thống nhất hệ thống CSS, kiểu chữ dùng chung & chống giật layout (`Errify.Web`):**
  - Bổ sung `scrollbar-gutter: stable;` (kèm fallback `@supports not (scrollbar-gutter: stable)` với `overflow-y: scroll;`) và `overflow-x: clip;` trong [app.css](file:///d:/Learn/Errify/src/Host/Errify.Web/wwwroot/app.css) nhằm loại bỏ hiện tượng giật ngang bố cục khi chuyển giữa trang không có thanh cuộn và trang có thanh cuộn.
  - Chuẩn hóa biến thiết kế trong [app.css](file:///d:/Learn/Errify/src/Host/Errify.Web/wwwroot/app.css) (`--radius-pill`, `--font-sans`, `--font-mono`), ép kế thừa `font-family: inherit` cho toàn bộ điều khiển biểu mẫu (`button`, `input`, `select`, `textarea`, `optgroup`, `option`) và thay thế toàn bộ các khai báo `font-family: ui-monospace, ...` rời rạc bằng `var(--font-mono)` trên 9 tệp CSS thành phần.
  - Sửa toàn bộ biến CSS chưa định nghĩa (`--brand`, `--success-ink`, `--danger-ink`, `--text-muted`, `--surface-subtle`) tại [MyCards.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/MyCards.razor.css), [AccountSettings.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/AccountSettings.razor.css), [Contribute.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Contribute.razor.css) và [Donate.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Donate.razor.css); khắc phục triệt để lỗi nút lọc loại thẻ ở `/cards` bị trắng chữ hòa vào nền khi đang chọn (`active`) và khi hover.
- **Ẩn thanh menu chính khi vào giao diện quản trị (`Errify.Web`):**
  - Cập nhật [MainLayout.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/MainLayout.razor) theo dõi `NavigationManager.LocationChanged` để tự động ẩn thanh menu bên chính (`app-sidebar`) và nút hamburger khi ở tuyến `/admin`, đồng thời hiển thị liên kết **Errify** trên thanh topbar và nút `← Về giao diện học` trong [Admin.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Admin.razor).
- **Ẩn mã nội bộ trong các ô chọn (`Errify.Web`):**
  - Cập nhật [Contribute.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Contribute.razor), [QuestionToolsDrawer.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/QuestionToolsDrawer.razor), [AdminQuestionsSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminQuestionsSection.razor) và [Profile.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Profile.razor) để các `<select>` và thẻ chọn nhanh chỉ hiển thị tên tiếng Việt dễ đọc (ẩn các mã như `FOR_SINCE_CONFUSION`, `(vi)`, `Asia/Ho_Chi_Minh`) trong khi giữ nguyên `value` gửi lên API.
- **Kiểm thử tự động:** Bổ sung 2 bài kiểm thử bUnit trong [SidebarAndProfileBunitTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Web/SidebarAndProfileBunitTests.cs).

### Verified (Kiểm chứng)
- `dotnet build Errify.sln --no-restore --nologo`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "Category=Unit" --no-build --nologo`: **PASS 252/252** (0 Failed, 0 Skipped).

## [Feature - Sidebar Empty-Space Toggle, Account/Password Settings, Profile Data Export & Collectible Cards] - 2026-11-28

### Added & Changed (Bổ sung & Cải tiến)
- **Sửa cơ chế thu phóng thanh menu bên (`Errify.Web`):**
  - Gỡ bỏ nút thu phóng desktop vốn bị đẩy xuống dưới khi thu gọn trong [MainLayout.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/MainLayout.razor) và [MainLayout.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/MainLayout.razor.css); thay bằng bấm trực tiếp vào khoảng trống trên thanh menu bên để chuyển đổi thu gọn/mở rộng, đồng thời chặn nổi bọt (`@onclick:stopPropagation="true"`) trên logo và `<nav>` trong [NavMenu.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/NavMenu.razor).
- **Trang cập nhật thông tin cá nhân & đổi mật khẩu (`Errify.Identity`, `Errify.Api`, `Errify.Web`):**
  - Mở rộng [User.cs](file:///d:/Learn/Errify/src/Modules/Identity/Errify.Identity.Domain/Entities/User.cs) với `DisplayName`, `Bio`, `PhoneNumber`, phương thức `UpdatePersonalInfo` và `ChangePassword`, kèm migration [20261128000002_AddUserPersonalInfo.cs](file:///d:/Learn/Errify/src/Modules/Identity/Errify.Identity.Infrastructure/Persistence/Migrations/20261128000002_AddUserPersonalInfo.cs).
  - Thêm [UpdateMyAccountCommand.cs](file:///d:/Learn/Errify/src/Modules/Identity/Errify.Identity.Application/Commands/UpdateMyAccount/UpdateMyAccountCommand.cs), [ChangeMyPasswordCommand.cs](file:///d:/Learn/Errify/src/Modules/Identity/Errify.Identity.Application/Commands/ChangeMyPassword/ChangeMyPasswordCommand.cs) và các API `GET/PATCH /api/v1/auth/account`, `POST /api/v1/auth/change-password` trong [AuthEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/AuthEndpoints.cs).
  - Tạo trang [AccountSettings.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/AccountSettings.razor) (`/account`) và thêm lối tắt trong [UserAccountMenu.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/UserAccountMenu.razor) cùng [Profile.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Profile.razor).
- **Tính năng xuất toàn bộ dữ liệu hồ sơ người dùng (`Errify.Api`, `Errify.Web`):**
  - Thêm endpoint `GET /api/v1/users/me/export` trong [UserProfileEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/UserProfileEndpoints.cs) xuất bản sao JSON đầy đủ (tài khoản không chứa mật khẩu/token, cài đặt, quyền riêng tư, XP/Streak, thẻ đã nhận, phân tích lỗi sai, hàng đợi ôn tập và thông báo).
  - Thêm JS helper [fileDownload.js](file:///d:/Learn/Errify/src/Host/Errify.Web/wwwroot/js/fileDownload.js) và tích hợp nút **Xuất dữ liệu** trên [Profile.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Profile.razor).
- **Hệ thống & Menu "Các thẻ của tôi" (`Errify.Gamification`, `Errify.Api`, `Errify.Web`):**
  - Thêm [CardEnums.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Domain/Enums/CardEnums.cs), [CardDefinition.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Domain/Entities/CardDefinition.cs), [UserCard.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Domain/Entities/UserCard.cs), [CardAwardService.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Application/Services/CardAwardService.cs), [GetMyCardsQuery.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Application/Queries/GetMyCards/GetMyCardsQuery.cs) và migration [20261128000001_AddCollectibleCards.cs](file:///d:/Learn/Errify/src/Modules/Gamification/Errify.Gamification.Infrastructure/Persistence/Migrations/20261128000001_AddCollectibleCards.cs) với 15 thẻ chia theo 6 loại (*Thẻ Từ vựng, Thẻ Ngữ pháp, Phát âm & Chính tả, Chuỗi ngày, Cột mốc, Cộng đồng*) và bộ đếm thứ tự người nhận tuần tự toàn hệ thống (`RecipientNumber`).
  - Thêm endpoint `GET /api/v1/gamification/me/cards` trong [GamificationEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/GamificationEndpoints.cs), bổ sung mục **Các thẻ của tôi** vào [NavMenu.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/NavMenu.razor) và tạo trang [MyCards.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/MyCards.razor) (`/cards`).
- **Kiểm thử tự động:** Thêm [AccountAndPasswordTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Identity/AccountAndPasswordTests.cs), [CollectibleCardsTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Gamification/CollectibleCardsTests.cs) và mở rộng [SidebarAndProfileBunitTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Web/SidebarAndProfileBunitTests.cs).

### Verified (Kiểm chứng)
- `dotnet build Errify.sln --no-restore --nologo`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "Category=Unit" --no-build --nologo`: **PASS 250/250** (0 Failed, 0 Skipped; bao gồm `CleanArchitectureTests`, `DeterminismTests`, `WebInv01GuardrailTests` và 7 test mới).

## [Feature - Sticky Collapsible Sidebar, User Search, Minimalist Profile & Responsive UI] - 2026-11-28

### Added & Changed (Bổ sung & Cải tiến)
- **Thanh menu bên cố định (Sticky Collapsible Sidebar) kèm icon (`Errify.Web`):**
  - Tái cấu trúc [MainLayout.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/MainLayout.razor) và [MainLayout.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/MainLayout.razor.css) sang bố cục 2 cột với thanh menu bên (`position: sticky; top: 0; height: 100vh`) chứa logo Errify ở trên cùng và nút thu phóng mượt mà (phóng to: icon + tên đầy đủ; thu nhỏ: chỉ hiển thị icon).
  - Cập nhật [NavMenu.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/NavMenu.razor) và [NavMenu.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/NavMenu.razor.css) gắn icon SVG cho toàn bộ 8 mục điều hướng và tự động ẩn nhãn chữ khi thu nhỏ.
- **Menu tài khoản icon user & Chuông thông báo (`Errify.Web`):**
  - Tạo [UserAccountMenu.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/UserAccountMenu.razor) thay thế pill email trực tiếp bằng nút icon user; khi bấm mở menu thả xuống gồm thông tin email, vai trò, nút **Hồ sơ** (`/profile`) và nút **Đăng xuất** (đóng bằng `Escape` hoặc click ngoài).
  - Đặt [NotificationBell.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/NotificationBell.razor) ngay bên trái nút icon user trên thanh topbar.
- **Thanh tìm kiếm người dùng & API tìm kiếm/hồ sơ công khai (`Errify.Identity`, `Errify.Api`, `Errify.Web`):**
  - Bổ sung [SearchUsersDirectoryQuery.cs](file:///d:/Learn/Errify/src/Modules/Identity/Errify.Identity.Application/Queries/SearchUsersDirectory/SearchUsersDirectoryQuery.cs), [GetPublicUserIdentityQuery.cs](file:///d:/Learn/Errify/src/Modules/Identity/Errify.Identity.Application/Queries/GetPublicUserIdentity/GetPublicUserIdentityQuery.cs) và `SearchUsersDirectoryAsync` trên [IIdentityRepository.cs](file:///d:/Learn/Errify/src/Modules/Identity/Errify.Identity.Application/Abstractions/IIdentityRepository.cs) / [IdentityRepository.cs](file:///d:/Learn/Errify/src/Modules/Identity/Errify.Identity.Infrastructure/Persistence/IdentityRepository.cs) có ẩn bớt email với người xem khác để bảo vệ quyền riêng tư.
  - Bổ sung `GET /api/v1/users/search` và `GET /api/v1/users/{id:guid}` trong [UserProfileEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/UserProfileEndpoints.cs) cùng các phương thức tương ứng trong [IErrifyApiClient.cs](file:///d:/Learn/Errify/src/Host/Errify.Web/Services/Api/IErrifyApiClient.cs), [ErrifyApiClient.cs](file:///d:/Learn/Errify/src/Host/Errify.Web/Services/Api/ErrifyApiClient.cs) và [AuthModels.cs](file:///d:/Learn/Errify/src/Host/Errify.Web/Models/AuthModels.cs).
  - Tạo [UserSearchBar.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/UserSearchBar.razor) trên thanh topbar cho phép tìm kiếm người dùng theo thời gian thực (debounce) và điều hướng sang `/profile/{userId}`.
- **Giao diện Hồ sơ người dùng tối giản & hiện đại (`Errify.Web`):**
  - Tạo [Profile.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Profile.razor) và [Profile.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Profile.razor.css) hỗ trợ `/profile` (hồ sơ cá nhân gồm 3 tab *Tổng quan*, *Cài đặt học tập*, *Quyền riêng tư* kết nối `PATCH /api/v1/users/me/settings` và `PATCH /api/v1/users/me/privacy`) và `/profile/{UserId:guid}` (xem hồ sơ người dùng khác tôn trọng trạng thái công khai/riêng tư).
- **Responsive toàn diện cho cả Khách/Học viên và Admin (`Errify.Web`):**
  - Chuyển sidebar chính thành off-canvas drawer có nút hamburger & backdrop trên màn hình `<= 960px`.
  - Tối ưu [Admin.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Admin.razor.css) (sidebar Admin chuyển thanh tab cuộn ngang dưới `1180px`, toolbar/KPI/pagination/drawer gọn gàng trên mobile) cùng [app.css](file:///d:/Learn/Errify/src/Host/Errify.Web/wwwroot/app.css), [Home.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Home.razor.css), [Practice.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Practice.razor.css), [Review.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Review.razor.css), [Leaderboard.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Leaderboard.razor.css) và [Donate.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Donate.razor.css).
- **Kiểm thử tự động:** Thêm [UserDirectorySearchTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Identity/UserDirectorySearchTests.cs) và [SidebarAndProfileBunitTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Web/SidebarAndProfileBunitTests.cs).

### Verified (Kiểm chứng)
- `dotnet build Errify.sln --no-restore --nologo`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "Category=Unit" --no-build --nologo`: **PASS 243/243** (bao gồm `CleanArchitectureTests`, `DeterminismTests`, `WebInv01GuardrailTests` và 8 unit/bUnit test mới).

## [Feature - Community Contributions, Leaderboards, AI Generator 100 & Feedback System] - 2026-11-28

### Added & Changed (Bổ sung & Cải tiến)
- **Đóng góp câu hỏi từ người dùng, Kiểm duyệt Admin & Hiển thị tác giả khi học (`Errify.QuestionBank`, `Errify.Learning`, `Errify.Api`, `Errify.Web`):**
  - Mở rộng [Question.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Domain/Entities/Question.cs) với [QuestionApprovalStatus.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Domain/Enums/QuestionApprovalStatus.cs) (`PendingApproval`, `Approved`, `Rejected`), `QuestionSource.UserContributed`, `ContributedByUserId`, `ContributedByName`, `ReviewedByUserId`, `ReviewedAtUtc`, `RejectionReason` cùng migration [20261128000002_AddQuestionContributionApproval.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Infrastructure/Persistence/Migrations/20261128000002_AddQuestionContributionApproval.cs).
  - Cập nhật [QuestionBankGateway.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Infrastructure/Contracts/QuestionBankGateway.cs) chỉ chọn câu hỏi đã duyệt (`Approved`) vào phiên học và truyền `ContributedByName` sang [LearningSessionModels.cs](file:///d:/Learn/Errify/src/Modules/Learning/Errify.Learning.Application/Models/LearningSessionModels.cs) để hiển thị badge tác giả trên [Practice.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Practice.razor).
  - Thêm các API trong [QuestionContributionEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/QuestionContributionEndpoints.cs) (đóng góp trực tiếp, tải JSON hàng loạt, tải file JSON mẫu `errify-question-template.json`, xem đóng góp của tôi, catalog 38 mã lỗi & 18 chủ đề, BXH đóng góp câu hỏi) và API duyệt/từ chối trong [AdminQuestionEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/AdminQuestionEndpoints.cs).
  - Thêm trang [Contribute.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Contribute.razor) (`/contribute` — nhập trực tiếp, tải/dán JSON, tải JSON mẫu & sao chép Prompt mẫu cho AI, theo dõi trạng thái duyệt) và bổ sung cột tác giả, bộ lọc trạng thái duyệt cùng nút **Duyệt / Từ chối** trong [AdminQuestionsSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminQuestionsSection.razor).
- **Nâng cấp bộ sinh câu hỏi AI (`Errify.QuestionBank`, `Errify.Web`):**
  - Nâng giới hạn sinh từ `10`/`20` lên **`100` câu hỏi** trong [GenerateQuestionsCommand.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Application/Commands/GenerateQuestions/GenerateQuestionsCommand.cs) kèm cơ chế tự động chia batch (tối đa 15 câu/lần gọi LLM) và phân bổ đều khi chọn nhiều mã lỗi sai.
  - Bổ sung [QuestionCatalog.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Application/Models/QuestionCatalog.cs) (18 chủ đề chuẩn) và nâng cấp [QuestionToolsDrawer.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/QuestionToolsDrawer.razor) sang dropdown chọn chủ đề, giới hạn 1–100 câu kèm nút chọn nhanh và danh sách đề xuất đầy đủ **38 mã lỗi chuẩn** (lấy từ `StarterTaxonomyV1`) cho phép chọn đa mã lỗi.
- **Bảng xếp hạng Đóng góp câu hỏi & BXH Ủng hộ chuyển khoản tự động cộng dồn (`Errify.UserProfile`, `Errify.Api`, `Errify.Web`):**
  - Thêm entity [DonationRecord.cs](file:///d:/Learn/Errify/src/Modules/UserProfile/Errify.UserProfile.Domain/Entities/DonationRecord.cs) (chuẩn hóa `NormalizedDonorKey` duy nhất để tự động cộng dồn `TotalAmountVnd` và `DonationCount` khi 1 người ủng hộ nhiều lần), command/query [DonationRecordHandlers.cs](file:///d:/Learn/Errify/src/Modules/UserProfile/Errify.UserProfile.Application/Commands/DonationRecords/DonationRecordHandlers.cs) và migration [20261128000002_AddDonationRecordsAndFeedbacks.cs](file:///d:/Learn/Errify/src/Modules/UserProfile/Errify.UserProfile.Infrastructure/Persistence/Migrations/20261128000002_AddDonationRecordsAndFeedbacks.cs).
  - Thêm trang [Leaderboard.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Leaderboard.razor) (`/leaderboard` gồm 2 tab BXH Đóng góp câu hỏi & BXH Ủng hộ chuyển khoản), nhúng Bảng vàng tri ân vào [Donate.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Donate.razor), và bổ sung tab **Danh sách Ủng hộ (BXH)** cho Admin tự nhập/cộng dồn/sửa/xóa trong [AdminDonationSettingsSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminDonationSettingsSection.razor).
- **Hệ thống Góp ý người dùng & Xử lý góp ý Admin (`Errify.UserProfile`, `Errify.Api`, `Errify.Web`):**
  - Thêm entity [UserFeedback.cs](file:///d:/Learn/Errify/src/Modules/UserProfile/Errify.UserProfile.Domain/Entities/UserFeedback.cs), [FeedbackEnums.cs](file:///d:/Learn/Errify/src/Modules/UserProfile/Errify.UserProfile.Domain/Enums/FeedbackEnums.cs), [UserFeedbackHandlers.cs](file:///d:/Learn/Errify/src/Modules/UserProfile/Errify.UserProfile.Application/Commands/Feedbacks/UserFeedbackHandlers.cs) và [FeedbackEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/FeedbackEndpoints.cs).
  - Thêm trang [Feedback.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Feedback.razor) (`/feedback` cho người dùng gửi và theo dõi trạng thái + phản hồi Admin) cùng [AdminFeedbackSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminFeedbackSection.razor) và [FeedbackReviewDrawer.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/FeedbackReviewDrawer.razor) trên [Admin.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Admin.razor).
- **Kiểm thử tự động:** Thêm [QuestionContributionAndAiBatchTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/QuestionBank/QuestionContributionAndAiBatchTests.cs), [DonationLedgerAndFeedbackTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/UserProfile/DonationLedgerAndFeedbackTests.cs) và [CommunityUiBunitTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Web/CommunityUiBunitTests.cs).

### Verified (Kiểm chứng)
- `dotnet build Errify.sln --no-restore`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build --filter "Category=Unit"`: **PASS 235/235** (bao gồm `CleanArchitectureTests`, `DeterminismTests`, `WebInv01GuardrailTests` và 10 unit/bUnit test mới).
- `docker compose up -d --build backend-api frontend-blazor` (WSL): **PASS** — các bảng `user_profile.donation_records`, `user_profile.user_feedbacks` và cột duyệt/tác giả của `question_bank.questions` được migrate tự động; các endpoint mới và trang Blazor đều trả về **HTTP 200**.

## [Feature - Donation Configuration & Public Support UI] - 2026-11-28

### Added & Changed (Bổ sung & Cải tiến)
- **Backend — Lưu trữ & API cấu hình Ủng hộ (`Errify.UserProfile` & `Errify.Api`):**
  - Thêm entity singleton [DonationSettings.cs](file:///d:/Learn/Errify/src/Modules/UserProfile/Errify.UserProfile.Domain/Entities/DonationSettings.cs) cùng query/command [GetDonationSettingsQuery.cs](file:///d:/Learn/Errify/src/Modules/UserProfile/Errify.UserProfile.Application/Queries/GetDonationSettings/GetDonationSettingsQuery.cs) và [UpdateDonationSettingsCommand.cs](file:///d:/Learn/Errify/src/Modules/UserProfile/Errify.UserProfile.Application/Commands/UpdateDonationSettings/UpdateDonationSettingsCommand.cs) (kiểm tra hợp lệ tên ngân hàng, số tài khoản, chặn scheme nguy hiểm cho ảnh mã QR).
  - Thêm EF Core migration [20261128000001_AddDonationSettings.cs](file:///d:/Learn/Errify/src/Modules/UserProfile/Errify.UserProfile.Infrastructure/Persistence/Migrations/20261128000001_AddDonationSettings.cs) tạo bảng `user_profile.donation_settings`.
  - Thêm [DonationEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/DonationEndpoints.cs): `GET /api/v1/donation-settings` (công khai), `GET/PUT /api/v1/admin/donation-settings` (Admin).
- **Frontend — Giao diện quản trị & hiển thị cho người dùng (`Errify.Web`):**
  - Thêm mục **Cấu hình Ủng hộ** trong [Admin.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Admin.razor) và component [AdminDonationSettingsSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminDonationSettingsSection.razor) hỗ trợ chọn nhanh ngân hàng, nhập số tài khoản, chủ tài khoản, lời nhắn, tải ảnh mã QR trực tiếp (PNG/JPEG/WEBP <= 512 KB) hoặc dán URL ảnh/VietQR kèm khung xem trước trực tiếp.
  - Thêm component dùng chung [DonationInfoCard.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/DonationInfoCard.razor) (có nút sao chép số tài khoản 1 chạm qua [clipboardHelper.js](file:///d:/Learn/Errify/src/Host/Errify.Web/wwwroot/js/clipboardHelper.js)) và [DonationModal.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Shared/DonationModal.razor).
  - Thêm mục **Ủng hộ** trên thanh Menu ([NavMenu.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/NavMenu.razor)) dẫn tới trang [Donate.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Donate.razor) (`/donate`) và thêm nút **♥ Ủng hộ** mở nhanh Modal ngay bên cạnh nút **Luyện tập phiên mới** tại [Home.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Home.razor) và [Practice.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Practice.razor).
- **Kiểm thử tự động:** Thêm [DonationSettingsTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/UserProfile/DonationSettingsTests.cs) và [DonationUiBunitTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Web/DonationUiBunitTests.cs).

### Verified (Kiểm chứng)
- `dotnet build Errify.sln --no-restore`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build --filter "Category=Unit"`: **PASS 225/225** (bao gồm `CleanArchitectureTests`, `DeterminismTests`, `WebInv01GuardrailTests` và 8 unit/bUnit test mới cho tính năng Ủng hộ).
- `docker compose up -d --build backend-api frontend-blazor` (WSL): **PASS** — bảng `user_profile.donation_settings` được tạo tự động, `GET /api/v1/donation-settings` và `GET /donate` đều trả về **HTTP 200**.

## [Feature - Admin Console Redesign: Data Tables, Inline Drawer Editing & Action Controls] - 2026-11-28

### Added & Changed (Bổ sung & Cải tiến)
- **Tái thiết kế toàn diện giao diện Quản trị `/admin` thành Admin Console chuyên nghiệp (`Errify.Web`):**
  - Chuyển bố cục sang dạng Workspace có **Sidebar điều hướng** phân nhóm nghiệp vụ (*Vận hành nghiệp vụ*: Tổng quan, Ngân hàng Câu hỏi, Người dùng & Phân quyền; *Hệ thống AI*: Cấu hình AI & API Key, AI Playground), mở rộng chiều rộng hiển thị lên `1440px` trong [MainLayout.razor.css](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Layout/MainLayout.razor.css) và tách nhỏ [Admin.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Pages/Admin.razor) thành các component độc lập trong `src/Host/Errify.Web/Components/Admin/`.
  - **Bảng dữ liệu Ngân hàng Câu hỏi ([AdminQuestionsSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminQuestionsSection.razor)):** Hỗ trợ tìm kiếm tự do, lọc theo trình độ CEFR (`A1`–`C2`), nguồn tạo (`Manual`/`JsonImport`/`AiGenerated`), mã lỗi (`ErrorPatternCode`), sắp xếp tăng/giảm theo cột và phân trang. Nhấn trực tiếp vào dòng mở [QuestionEditorDrawer.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/QuestionEditorDrawer.razor) để xem và chỉnh sửa trực tiếp; cột **Action** chứa nút **Nhân bản** và **Xóa** (có xác nhận qua [ConfirmDeleteModal.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/ConfirmDeleteModal.razor)); công cụ **Sinh bằng AI** và **Import JSON** gom gọn vào [QuestionToolsDrawer.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/QuestionToolsDrawer.razor).
  - **Bảng dữ liệu Người dùng & Phân quyền ([AdminUsersSection.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/AdminUsersSection.razor)):** Hỗ trợ tìm kiếm theo email, lọc theo Vai trò, trạng thái Xác thực email, trạng thái Khóa, sắp xếp theo cột và phân trang. Nhấn trực tiếp vào dòng mở [UserEditorDrawer.razor](file:///d:/Learn/Errify/src/Host/Errify.Web/Components/Admin/UserEditorDrawer.razor) để xem chi tiết và chỉnh sửa trực tiếp; cột **Action** chứa các nút điều khiển đặc biệt (**Cấp Admin / Hạ Learner**, **Khóa 24h / Mở khóa**) và nút **Xóa** kèm bảo vệ không cho tự hạ quyền/tự khóa/tự xóa chính mình hoặc tác động lên Admin cuối cùng.
- **Bổ sung Backend APIs cho `QuestionBank`, `Identity` và `Errify.Api`:**
  - `QuestionBank`: Thêm [SearchAdminQuestionsQuery.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Application/Queries/SearchAdminQuestions/SearchAdminQuestionsQuery.cs), [UpdateQuestionCommand.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Application/Commands/UpdateQuestion/UpdateQuestionCommand.cs), [DeleteQuestionCommand.cs](file:///d:/Learn/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Application/Commands/DeleteQuestion/DeleteQuestionCommand.cs) cùng 3 endpoint `GET /api/v1/admin/questions/paged`, `PUT /api/v1/admin/questions/{id}`, `DELETE /api/v1/admin/questions/{id}` trong [AdminQuestionEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/AdminQuestionEndpoints.cs).
  - `Identity`: Mở rộng `User` (`SetEmailVerified`, `LockOut`), thêm [UpdateAdminUserCommand.cs](file:///d:/Learn/Errify/src/Modules/Identity/Errify.Identity.Application/Commands/UpdateAdminUser/UpdateAdminUserCommand.cs), [LockUserCommand.cs](file:///d:/Learn/Errify/src/Modules/Identity/Errify.Identity.Application/Commands/LockUser/LockUserCommand.cs), [DeleteUserCommand.cs](file:///d:/Learn/Errify/src/Modules/Identity/Errify.Identity.Application/Commands/DeleteUser/DeleteUserCommand.cs), mở rộng lọc/sắp xếp trên `GET /api/v1/admin/users` và thêm `PUT /{id}`, `POST /{id}/lock`, `DELETE /{id}` trong [AdminUserEndpoints.cs](file:///d:/Learn/Errify/src/Host/Errify.Api/Endpoints/AdminUserEndpoints.cs).
- **Bổ sung kiểm thử tự động:**
  - [AdminQuestionManagementTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/QuestionBank/AdminQuestionManagementTests.cs), [AdminUserManagementTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Identity/AdminUserManagementTests.cs) và [AdminConsoleBunitTests.cs](file:///d:/Learn/Errify/tests/Errify.Tests/Unit/Web/AdminConsoleBunitTests.cs).
- **Hỗ trợ nạp biến môi trường `.env` local cho `AdminBootstrap` & `AiOptions` trong [docker-compose.yml](file:///d:/Learn/Errify/docker-compose.yml):**
  - Truyền `AdminBootstrap__Email`, `AdminBootstrap__Password`, `AdminBootstrap__AutoPromoteFirstUser` và các biến `AiOptions__*` từ tệp `.env` local (đã được `.gitignore` loại trừ khỏi Git) vào service `backend-api` với giá trị mặc định an toàn.

### Verified (Kiểm chứng)
- `dotnet build Errify.sln`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build --filter "Category=Unit"`: **PASS 217/217** (bao gồm `CleanArchitectureTests`, `DeterminismTests`, `WebInv01GuardrailTests` và 9 unit/bUnit test mới cho Admin Console).
- `docker compose up -d --build` (WSL Docker Engine 29.6.1): **PASS** — toàn bộ 6 container (`errify-api`, `errify-web`, `errify-postgres`, `errify-redis`, `errify-seq`, `errify-prometheus`) hoạt động ổn định; `GET http://localhost:5000/health` và `GET http://localhost:5001/` đều trả về **HTTP 200**.

## [Fix - Static CSS/JS Cache-Busting & Revalidation Headers] - 2026-11-28

### Fixed (Đã sửa)
- **Gắn chuỗi phiên bản theo build cho CSS/JS và đường dẫn tuyệt đối từ gốc trong [App.razor](file:///home/moma/Desktop/Duy/Errify/src/Host/Errify.Web/Components/App.razor):**
  - Thêm `?v=@AssetVersion` (`ModuleVersionId` của assembly `Errify.Web`) và đổi sang đường dẫn tuyệt đối `/app.css`, `/Errify.Web.styles.css`, `/favicon.png`, `/js/authSession.js`, `/js/tutorScroll.js`, `/js/tutorAudio.js`, `/js/audioRecorder.js`, `/_framework/blazor.web.js` để tránh trình duyệt giữ cache CSS/JS cũ qua các lần deploy cùng tên miền tunnel.
- **Thêm header `Cache-Control: public, max-age=0, must-revalidate` cho `.css` và `.js` trong [Program.cs](file:///home/moma/Desktop/Duy/Errify/src/Host/Errify.Web/Program.cs):**
  - Cấu hình `StaticFileOptions.OnPrepareResponse` trên `UseStaticFiles` bắt buộc trình duyệt xác thực lại tệp CSS/JS khi deploy bản mới.
- **Bổ sung kiểm thử tự động trong [WebInv01GuardrailTests.cs](file:///home/moma/Desktop/Duy/Errify/tests/Errify.Tests/Unit/Web/WebInv01GuardrailTests.cs):**
  - Thêm test `AppRazor_ShouldUseRootRelativeVersionedCssAndJsAssets` bảo đảm các tài nguyên CSS/JS trong `App.razor` luôn dùng đường dẫn gốc kèm `?v=@AssetVersion`.

### Verified (Kiểm chứng)
- `dotnet build Errify.sln -c Release --no-restore` & `dotnet format Errify.sln --verify-no-changes --no-restore` trong container `mcr.microsoft.com/playwright/dotnet:v1.49.0-jammy`: **PASS (0 Warning, 0 Error)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj -c Release --no-build --filter "Category=Unit"`: **PASS 208/208** (bao gồm `AppRazor_ShouldUseRootRelativeVersionedCssAndJsAssets`).
## [Fix - CD SSH Stdout Capture & Explicit Image Args] - 2026-11-28

### Fixed (Đã sửa)
- **Thay thế `appleboy/ssh-action@v1.2.0` bằng OpenSSH chuẩn trong [cd.yml](file:///home/moma/Desktop/Duy/Errify/.github/workflows/cd.yml):**
  - Khắc phục lỗi `REMOTE_STDOUT` rỗng (`ERROR: DEPLOY_WEB_URL was not returned by remote deployment script.`) do `appleboy/ssh-action@v1.2.0` không xuất `outputs.stdout` khi bật `capture_stdout: true`.
  - Dùng `ssh` với khóa tạm thời (`mktemp -d`, hỗ trợ cả `PROD_SSH_PASSPHRASE` qua `ssh-agent` + `SSH_ASKPASS` và xóa dọn qua `trap cleanup EXIT`), ghi luồng output an toàn vào `${RUNNER_TEMP}/remote-deploy.log` qua `tee` (không lộ secret), sau đó đọc `DEPLOY_WEB_URL` và `DEPLOY_HEALTH_URL` trực tiếp từ file log này ở bước `Publish Demo Web URL`.
  - Truyền tường minh `ERRIFY_IMAGE_TAG`, `ERRIFY_API_IMAGE` và `ERRIFY_WEB_IMAGE` qua tham số dòng lệnh của [deploy.sh](file:///home/moma/Desktop/Duy/Errify/deploy.sh) thay vì phụ thuộc biến môi trường SSH session.
- **Cập nhật thông điệp số schema trong [deploy.sh](file:///home/moma/Desktop/Duy/Errify/deploy.sh):** Sửa log migration từ `all 9 schemas` thành `all 10 schemas` khớp với schema `ai_integration` hiện tại.

### Verified (Kiểm chứng)
- `bash -n deploy.sh`: **PASS**.
- `yaml.safe_load` phân tích [cd.yml](file:///home/moma/Desktop/Duy/Errify/.github/workflows/cd.yml) và kiểm tra cú pháp `bash -n` toàn bộ các script bước triển khai (bao gồm cả script `REMOTE_EOF` và `ASKPASS_EOF`): **PASS**.

## [Feature - Admin Portal Expansion: Users, Manual/JSON Questions & Stats] - 2026-11-28

### Added (Bổ sung)
- **Quản lý người dùng & phân quyền từ giao diện Admin (`Identity` & `Errify.Api`):**
  - Bổ sung [ListAdminUsersQuery.cs](file:///home/moma/Desktop/Duy/Errify/src/Modules/Identity/Errify.Identity.Application/Queries/ListAdminUsers/ListAdminUsersQuery.cs), [UpdateUserRoleCommand.cs](file:///home/moma/Desktop/Duy/Errify/src/Modules/Identity/Errify.Identity.Application/Commands/UpdateUserRole/UpdateUserRoleCommand.cs) (chặn tự hạ quyền bản thân và chặn hạ quyền `Admin` cuối cùng), [UnlockUserCommand.cs](file:///home/moma/Desktop/Duy/Errify/src/Modules/Identity/Errify.Identity.Application/Commands/UnlockUser/UnlockUserCommand.cs), cùng nhóm endpoint [AdminUserEndpoints.cs](file:///home/moma/Desktop/Duy/Errify/src/Host/Errify.Api/Endpoints/AdminUserEndpoints.cs) (`/api/v1/admin/users`: `GET /`, `PATCH /{id}/role`, `POST /{id}/unlock`).
- **Thống kê ngân hàng câu hỏi (`QuestionBank` & `AdminQuestionEndpoints`):**
  - Bổ sung [GetAdminQuestionStatsQuery.cs](file:///home/moma/Desktop/Duy/Errify/src/Modules/QuestionBank/Errify.QuestionBank.Application/Queries/GetAdminQuestionStats/GetAdminQuestionStatsQuery.cs) và endpoint `GET /api/v1/admin/questions/stats` thống kê tổng số câu theo nguồn (`Manual`, `JsonImport`, `AiGenerated`) và theo trình độ CEFR `A1`–`C2`.
- **Mở rộng trang Quản trị `/admin` lên 5 tab ([Admin.razor](file:///home/moma/Desktop/Duy/Errify/src/Host/Errify.Web/Components/Pages/Admin.razor), [Admin.razor.css](file:///home/moma/Desktop/Duy/Errify/src/Host/Errify.Web/Components/Pages/Admin.razor.css), [ErrifyApiClient.cs](file:///home/moma/Desktop/Duy/Errify/src/Host/Errify.Web/Services/Api/ErrifyApiClient.cs)):**
  - **Tổng quan & Thống kê:** KPI Người dùng, Ngân hàng câu hỏi, trạng thái AI Engine và biểu đồ phân bố trình độ `A1`–`C2`.
  - **Cấu hình AI & API Key** và **Thử nghiệm Model (Playground):** Quản lý preset/key/model và chạy thử nghiệm trực tiếp.
  - **Quản lý Câu hỏi:** Bổ sung chế độ **Tạo thủ công** (2–6 lựa chọn, chọn đáp án đúng) và **Import JSON** (kèm JSON mẫu lũy đẳng theo `externalKey`) bên cạnh **Sinh bằng AI**.
  - **Người dùng & Phân quyền:** Tìm kiếm theo email, cấp/thu hồi quyền `Admin` và mở khóa tài khoản bị lockout.

### Verified (Kiểm chứng)
- `dotnet build Errify.sln -c Release --no-restore` & `dotnet format Errify.sln --verify-no-changes --no-restore`: **PASS (0 Warning, 0 Error; Formatted 0 of 458 files)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj -c Release --no-build` (toàn bộ Unit + CleanArchitectureTests + DeterminismTests + WebInv01GuardrailTests + PostgreSQL Integration tests): **PASS 217/217** (bao gồm [AdminRoleAndBootstrapTests.cs](file:///home/moma/Desktop/Duy/Errify/tests/Errify.Tests/Unit/Identity/AdminRoleAndBootstrapTests.cs) và [AdminAiSettingsAndAuthMeTests.cs](file:///home/moma/Desktop/Duy/Errify/tests/Errify.Tests/Integration/AdminAiSettingsAndAuthMeTests.cs)).

## [Feature - Persistent F5 Session (BFF Cookie) & Admin AI Settings UI] - 2026-11-27

### Added & Fixed (Bổ sung & Sửa lỗi)
- **Khắc phục triệt để lỗi mất phiên đăng nhập khi nhấn `F5` / `Ctrl+F5` trên `Errify.Web` (giữ nguyên Zero-Storage INV-01):**
  - Bổ sung BFF Auth Proxy cùng origin (`src/Host/Errify.Web/Services/Auth/BffAuthEndpoints.cs`) cho `/bff/auth/login`, `/bff/auth/refresh`, `/bff/auth/logout` và JS interop tối giản (`src/Host/Errify.Web/wwwroot/js/authSession.js`) để chuyển tiếp cặp cookie `HttpOnly` (`errify_access_token`, `errify_refresh_token`) về trình duyệt thật thay vì chỉ lưu trong RAM của SignalR circuit.
  - Bổ sung `AuthSessionRefreshMiddleware` tự động làm mới Access Token một lần duy nhất trong HTTP GET pipeline trước khi Blazor SSR prerender, ghi `Set-Cookie` mới về trình duyệt và truyền cookie mới qua `HttpContext.Items` tránh xung đột *Refresh Token Reuse Detection*.
  - Bổ sung [ServerSideCookieBridge](file:///home/moma/Desktop/Duy/Errify/src/Host/Errify.Web/Services/Auth/ServerSideCookieBridge.cs) và [WebHostCookieAuthenticationHandler](file:///home/moma/Desktop/Duy/Errify/src/Host/Errify.Web/Services/Auth/WebHostCookieAuthenticationHandler.cs) (`UseAuthentication` + `UseAuthorization` trên `Errify.Web`) để truyền cặp cookie `HttpOnly` từ HTTP/WebSocket handshake vào InteractiveServer circuit qua `IHostEnvironmentAuthenticationStateProvider`, đảm bảo cả `F5`/`Ctrl+F5` lẫn điều hướng Enhanced Navigation tới `/practice`, `/review`, `/admin` (`@attribute [Authorize]`) hoạt động ổn định không mất phiên và không lỗi thiếu `IAuthenticationService`.
  - Cập nhật `AuthCookieStore` và `CookieAuthenticationStateProvider` nạp cookie từ bridge và `HttpContext`, gọi `/api/v1/auth/me` đồng bộ danh tính cùng claim vai trò (`Role`), cập nhật `Login.razor`, `MainLayout.razor`, `Routes.razor` (hiển thị trang 403 khi thiếu quyền Admin), `ForwardedHeadersOptions` và cấu hình lưu bền vững `DataProtection` keys trong Docker Production.
- **Phân quyền `Admin`, claim `role` trong JWT và cơ chế Bootstrap (`Identity` & `Errify.Api`):**
  - Thêm `UserRoles` (`Learner`, `Admin`), cột `role` trên `User` + `IdentityDbContext` (kèm EF Core migration `20261127000001_AddUserRole`), phát hành claim `"role"` trong `JwtTokenService`, trả `Role` ở `/api/v1/auth/login`, `/api/v1/auth/refresh` và endpoint mới `GET /api/v1/auth/me`.
  - Bổ sung `AdminBootstrapSeeder` (tạo hoặc nâng quyền tài khoản từ `AdminBootstrap:Email`/`Password`) và tùy chọn `AdminBootstrap:AutoPromoteFirstUser`.
- **Lưu trữ mã hóa AES-256-GCM & Hot-Reload cấu hình AI (`AIIntegration`, `QuestionBank`, `Errify.Api`):**
  - Thêm entity `AiProviderConfiguration`, `AiIntegrationDbContext` (schema `ai_integration`, migration `20261127000001_InitialAiIntegration`, nâng tổng số schema migrate lên 10) và `AesGcmAiSecretProtector` mã hóa API Key ở trạng thái nghỉ (chỉ trả hint che `••••••••xxxx`).
  - Thêm `CachedAiRuntimeSettingsProvider`, `OpenAiProviderDiagnosticClient`, các router động (`DynamicAiTutorStreamingClient`, `DynamicAiAudioGenerator`, `DynamicAiSpeechToTextGenerator`, `DynamicAiQuestionGenerator`), `RuntimeAwareAiQuestionGenerator` trong `QuestionBank` và cập nhật 4 client OpenAI hỗ trợ đọc `BaseUrl`/`ApiKey`/`Model` động theo từng request không cần restart container.
  - Thêm nhóm endpoint `AdminAiSettingsEndpoints` (`/api/v1/admin/ai-settings` GET/PUT, `/test`, `/models`, `/playground`) bảo vệ bởi policy `AdminOnly`.
- **Giao diện Quản trị `/admin` (`Errify.Web`) & cấu hình Production:**
  - Thêm liên kết **Quản trị** trong `NavMenu.razor` (chỉ hiển thị với role `Admin`) và trang `Admin.razor` với 3 tab: cấu hình AI & API Key (6 preset OpenAI, Gemini, OpenRouter, Groq, DeepSeek, Custom + tải model + test kết nối), AI Playground thử nghiệm model, và công cụ sinh câu hỏi AI + xem ngân hàng câu hỏi.
  - Cập nhật `docker-compose.prod.yml` và `.env.prod.example` với `AI_ENCRYPTION_KEY`, `ADMIN_BOOTSTRAP_*` và volume `web_dataprotection`.

### Verified (Kiểm chứng)
- `dotnet build Errify.sln -c Release --no-restore` & `dotnet format Errify.sln --verify-no-changes --no-restore`: **PASS (0 Warning, 0 Error; Formatted 0 of 453 files)**.
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj -c Release --no-build --filter "Category=Unit"`: **PASS 205/205** (bao gồm `CleanArchitectureTests`, `DeterminismTests`, `WebInv01GuardrailTests`, `BffAuthAndF5SessionTests`, `AdminRoleAndBootstrapTests`, `DynamicAiSettingsTests`).
- `dotnet test tests/Errify.Tests/Errify.Tests.csproj -c Release --no-build --filter "Category=Integration"` với PostgreSQL container: **PASS 10/10** (bao gồm `AdminAiSettingsAndAuthMeTests` kiểm chứng đủ 10 schema migration, `/api/v1/auth/me`, mã hóa key trong DB và hot-reload cấu hình AI).
- `dotnet test tests/Errify.Tests.E2E/Errify.Tests.E2E.csproj -c Release` chạy trên cụm Docker Compose đầy đủ với Playwright Chromium: **PASS 1/1** (`User_GoldenPath_Journey_ShouldSucceed`, bao gồm bước `ReloadAsync` mô phỏng `F5` giữ phiên đăng nhập và chuyển hướng `/practice`).
- `docker compose -f docker-compose.prod.yml --env-file .env.prod --profile tunnel config -q`: **PASS**.

## [Fix - Traefik v3.6 for Docker Engine 29+ API Compatibility] - 2026-11-27

### Fixed (Đã sửa)
- **Nâng cấp image Traefik từ `traefik:v3.2` lên `traefik:v3.6` (`docker-compose.prod.yml`):**
  - Khắc phục lỗi `Error response from daemon: client version 1.24 is too old. Minimum supported API version is 1.44` khi Traefik kết nối `/var/run/docker.sock` trên Docker Engine 29+, vốn làm Docker provider không khám phá được router và dẫn tới `404` trên endpoint `/health` qua Cloudflare Tunnel.
  - Traefik v3.6 tự động thương lượng phiên bản Docker Engine API (>= 1.44) mà vẫn giữ nguyên cấu hình Zero-Trust, các entrypoint `:80`, `:443`, `:8081` và middleware bảo mật hiện tại.

### Verified (Kiểm chứng)
- `docker compose -f docker-compose.prod.yml --env-file .env.prod --profile tunnel config -q`: **PASS**.
- Live Traefik `traefik:v3.6` trên Docker Engine `29.1.3` gắn `/var/run/docker.sock` và `./infra/traefik/dynamic`: `traefik healthcheck --ping` trả `OK`, router `:8081` định tuyến `/health` qua Docker labels trả HTTP `200`, chặn `/metrics` với `404`, và log Traefik không phát sinh lỗi `ERR` hay lỗi `client version 1.24 is too old`.

## [Fix - Production Migration Compose DNS & IPv6 Runtime] - 2026-11-27

### Fixed (Đã sửa)
- **Khắc phục lỗi phân giải DNS `Name or service not known` khi chạy EF Core migration trong CD (`deploy.sh`):**
  - Chuyển bước chạy `--migrate-only` từ `docker run --network errify-internal` sang `compose run --rm --no-deps -T -l traefik.enable=false ... backend-api --migrate-only` để kế thừa đầy đủ ngữ cảnh DNS/network của Docker Compose, tránh Traefik route traffic vào container tạm và tắt log/trace ngoại vi (`Observability__SeqServerUrl=""`, `Observability__OtlpTracesEndpoint=""`) trong lúc migrate.
  - Bổ sung hàm `ensure_internal_dns_alias` kiểm tra tự động kết nối `errify-internal` và alias DNS của `postgres`, `redis`, `seq` trước khi migrate; tự động `--force-recreate --no-deps` dịch vụ bị thiếu alias/IP và xuất chẩn đoán mạng an toàn (không lộ secret) nếu migration lỗi.
- **Đồng bộ tắt IPv6 trong runtime Docker image (`src/Host/Errify.Api/Dockerfile`, `src/Host/Errify.Web/Dockerfile`):**
  - Bổ sung `ENV DOTNET_SYSTEM_NET_DISABLEIPV6=1` vào stage `runtime` của cả `Errify.Api` và `Errify.Web` (nhất quán với stage `build` đã cấu hình).
- **Ghi log endpoint PostgreSQL an toàn trước khi migrate (`src/Host/Errify.Api/Program.cs`):**
  - Cập nhật `ApplyAllMigrationsAsync` nhận `connectionString`, trích xuất riêng `{Host}:{Port}` qua `DbConnectionStringBuilder` (tuyệt đối không log username, password hay chuỗi kết nối đầy đủ) trước khi migrate 9 schema.

### Verified (Kiểm chứng)
- `bash -n deploy.sh` và `docker compose -f docker-compose.prod.yml --env-file .env.prod --profile tunnel config -q`: **PASS**.
- `dotnet restore`, `dotnet build -c Release --no-restore`, `dotnet format --verify-no-changes` và `dotnet test --filter Category=Unit` (toàn bộ 190 Unit + CleanArchitectureTests + DeterminismTests): **PASS 100%**.
- Live Docker Compose E2E (`docker compose ... run --rm --no-deps -T -l traefik.enable=false ... backend-api --migrate-only` cùng container `backend-api` và `postgres:16-alpine` đang chạy trên mạng `internal: true`): **PASS** cả 2 lần chạy lũy đẳng qua 9 schema và kiểm chứng phát hiện alias hợp lệ/thiếu của `ensure_internal_dns_alias`.

## [Fix - EF Core Production Migration & --migrate-only] - 2026-11-27

### Fixed (Đã sửa)
- **Khắc phục lỗi thiếu `Microsoft.EntityFrameworkCore.Design` khi migrate trên `Errify.Api` (`src/Host/Errify.Api/Errify.Api.csproj`):**
  - Bổ sung `Microsoft.EntityFrameworkCore.Design` (`8.0.11`, kèm `PrivateAssets="all"`) vào đúng tầng Host `Errify.Api` để đảm bảo `dotnet ef` CLI hoạt động chuẩn xác khi chạy thủ công.
- **Chế độ `--migrate-only` & tối ưu migration Production (`src/Host/Errify.Api/Program.cs`, `deploy.sh`):**
  - Tách helper `ApplyAllMigrationsAsync` chạy `Database.MigrateAsync()` tuần tự qua toàn bộ 9 DbContext (`Outbox`, `Identity`, `UserProfile`, `QuestionBank`, `Learning`, `ErrorAnalysis`, `AdaptiveLearning`, `Gamification`, `Notification`) và hỗ trợ cờ dòng lệnh `--migrate-only` để tự động migrate xong rồi thoát mà không mở HTTP server.
  - Cập nhật `deploy.sh` chạy trực tiếp `docker run --rm --network errify-internal ... "$ERRIFY_API_IMAGE" --migrate-only` thay vì dựng container `mcr.microsoft.com/dotnet/sdk:8.0` tải `dotnet-ef` và biên dịch lại mã nguồn trên VPS.

### Verified (Kiểm chứng)
- `dotnet restore`, `dotnet build -c Release --no-restore` (0 Warning/0 Error), `dotnet format --verify-no-changes` và `dotnet test --filter Category=Unit` (toàn bộ Unit + CleanArchitectureTests + DeterminismTests): **PASS 100%**.
- `bash -n deploy.sh`: **PASS**.
- Build image `errify-api` thực tế từ Dockerfile và chạy 2 lần liên tiếp `--migrate-only` vào PostgreSQL 16 trống: **PASS** (đủ 9 schema có lịch sử migration, chạy lần 2 lũy đẳng không lỗi).

## [Phase 4 - Cloudflare Tunnel Demo & CD Web URL Reporting] - 2026-11-27

### Added (Đã thêm)
- **Cloudflare Quick Tunnel Container (`docker-compose.prod.yml`, `infra/traefik/dynamic/middlewares.yml`):**
  - Thêm service `cloudflared` (`cloudflare/cloudflared:2024.12.2`, `profiles: ["tunnel"]`) chạy kết nối outbound `tunnel --no-autoupdate --url http://traefik:8081` trên mạng `errify-edge` mà không mở thêm cổng nào ra host VPS.
  - Bổ sung entrypoint nội bộ `--entrypoints.tunnel.address=:8081` (`--entrypoints.tunnel.forwardedHeaders.insecure=true`) trên Traefik cùng middleware `tunnel-proto-https` (`X-Forwarded-Proto: https`) và các router `tunnel` cho `backend-api` (`/api`, `/health`, chặn `/metrics`) và `frontend-blazor` (`/`).
- **Script tự động khởi chạy tunnel & cập nhật môi trường (`scripts/start-cloudflare-tunnel.sh`):**
  - Khởi động `errify-cloudflared` trước, chờ lấy URL `https://<slug>.trycloudflare.com` từ container log, cập nhật an toàn `APP_DOMAIN`, `API_DOMAIN`, `TUNNEL_PUBLIC_URL` vào `.env.prod` (không làm biến đổi ký tự `$` trong hash bcrypt `MONITORING_BASIC_AUTH`) và ghi lưu vào `.tunnel-url` (đã thêm vào `.gitignore`).

### Changed (Thay đổi)
- **Tích hợp Tunnel Mode & Public Health Check vào `deploy.sh` & `.env.prod.example`:**
  - Khi `TUNNEL_MODE=1`, `deploy.sh` tự động gọi `scripts/start-cloudflare-tunnel.sh` trước khi `source .env.prod`, giữ profile `--profile tunnel` trong mọi lệnh Compose để tránh `--remove-orphans` xóa container tunnel, và chạy kiểm tra HTTP `200` qua URL tunnel công khai cho cả `/health` lẫn `/` trước khi xuất `DEPLOY_WEB_URL` và `DEPLOY_HEALTH_URL`.
- **Báo đường dẫn Web về GitHub Actions CD (`.github/workflows/cd.yml`):**
  - Dọn bỏ khối script trùng lặp trong job `deploy-production`, bật `capture_stdout: true` trên `appleboy/ssh-action`, truyền `TUNNEL_MODE=1` cùng tùy chọn `force_restart_tunnel`, và thêm bước `Publish Demo Web URL` trích xuất `DEPLOY_WEB_URL` ghi vào `$GITHUB_STEP_SUMMARY` và `environment.url`.

### Verified (Kiểm chứng)
- **Syntax, YAML & Security Audit:** `bash -n scripts/start-cloudflare-tunnel.sh` và `bash -n deploy.sh` đạt chuẩn; kiểm toán Python `yaml.safe_load` xác nhận `.github/workflows/cd.yml`, `docker-compose.prod.yml`, `middlewares.yml` hợp lệ, chỉ `traefik` mở `80`/`443`, `cloudflared` không mở cổng host và không rò rỉ secret.
- **Docker Compose & Env Update Unit Test:** `docker compose -f docker-compose.prod.yml --env-file .env.prod --profile tunnel config -q` hợp lệ với 0 lỗi/0 cảnh báo; kiểm thử cập nhật `.env` bảo toàn 100% hash bcrypt và các secret khác.
- **Traefik v3.2 Runtime Validation:** Khởi chạy `traefik:v3.2` với entrypoint `:8081` và `infra/traefik/dynamic/middlewares.yml` mới (gồm `tunnel-proto-https`), `traefik healthcheck --ping` trả `OK`.

## [Phase 4 - CD Automation: GitHub Actions Build, Push GHCR & Remote VPS Deploy] - 2026-11-27

### Added (Đã thêm)
- **P4-CD — Workflow Triển khai Liên tục Production (`.github/workflows/cd.yml`):**
  - **Trigger an toàn & chống chạy đè:** Chỉ kích hoạt khi `Errify CI/CD Pipeline` hoàn tất với kết quả `success` trên nhánh `master` (`workflow_run`), kèm `workflow_dispatch` (chỉ chạy trên `refs/heads/master`) hỗ trợ truyền `image_tag` tùy chọn để redeploy/rollback; thiết lập `concurrency` với `cancel-in-progress: false` và `permissions: contents: read` ở cấp workflow.
  - **Job `build-and-push` (GHCR):** Đăng nhập `ghcr.io` bằng `GITHUB_TOKEN` mặc định (`packages: write`), sử dụng `docker/setup-buildx-action@v3` và `docker/build-push-action@v6` với GHA build cache riêng cho từng image (`cd-api`, `cd-web`), build và đẩy `errify-api` và `errify-web` kèm 2 tag (`<commit_sha>` và `latest`) cùng OCI labels.
  - **Job `deploy-production` (Remote SSH Deploy):** Chạy trong GitHub Environment `production`, kiểm tra biến cấu hình bắt buộc (`PROD_SSH_HOST`, `PROD_SSH_USER`, `PROD_SSH_KEY`, `PROD_APP_DIR`) mà không in bất kỳ secret nào ra log, kết nối VPS qua `appleboy/ssh-action@v1.2.0`, cập nhật nhánh `master` (`git pull --ff-only origin master`), đăng nhập GHCR tạm thời qua stdin nếu có `GHCR_READ_TOKEN` (và tự `docker logout` khi thoát), truyền biến image tag SHA và thực thi `./deploy.sh BUILD_IMAGES=0 PULL_IMAGES=1`.

### Changed (Thay đổi)
- **Hỗ trợ nhận tham số CLI & ghi đè tag SHA từ CD (`deploy.sh`, `docker-compose.prod.yml`, `.env.prod.example`):**
  - `deploy.sh`: Bổ sung bộ phân tích tham số dạng `KEY=VALUE` (chạy được trực tiếp `./deploy.sh BUILD_IMAGES=0 PULL_IMAGES=1`), lưu và áp dụng lại override `ERRIFY_IMAGE_TAG` / `ERRIFY_API_IMAGE` / `ERRIFY_WEB_IMAGE` sau khi `source .env.prod`, bỏ cờ `--ignore-buildable` khi `PULL_IMAGES=1` và `BUILD_IMAGES=0` để Docker Compose kéo đúng image mới từ GHCR thay vì bỏ qua service có khối `build:`.
  - `docker-compose.prod.yml` & `.env.prod.example`: Đổi image mặc định sang `ghcr.io/vynhatduy/errify-api:latest` / `ghcr.io/vynhatduy/errify-web:latest` và bổ sung chú thích `ERRIFY_IMAGE_TAG`.

### Verified (Kiểm chứng)
- **CD Workflow YAML & Security Audit:** `yaml.safe_load` hợp lệ; kiểm toán tĩnh xác nhận trigger chỉ nhận `master` + CI `success`, không dùng `set -x` và không echo secret ra console.
- **Deploy Script & Compose Rendering:** `bash -n deploy.sh` đạt chuẩn; `docker compose -f docker-compose.prod.yml --env-file ... config` nạp đúng image tag SHA (`ghcr.io/vynhatduy/errify-api:sha-deadbeef`, `ghcr.io/vynhatduy/errify-web:sha-deadbeef`) với 0 cảnh báo; kiểm thử bộ parse CLI của `deploy.sh` xác nhận `./deploy.sh BUILD_IMAGES=0 PULL_IMAGES=1` giữ đúng giá trị `BUILD_IMAGES=0`, `PULL_IMAGES=1` và image tag override sau khi `source .env.prod`.

## [Phase 4 - Slice 3: Production Deployment & Security (Traefik, SSL & Zero-Trust)] - 2026-11-27

### Added (Đã thêm)
- **P4-01 — Luồng CI/CD tự động trên GitHub Actions (`.github/workflows/ci.yml`):**
  - **Trigger & Điều phối:** Tự động kích hoạt khi `push` lên `master` hoặc `pull_request` trên mọi nhánh, bật `concurrency` hủy run cũ trên nhánh PR, thiết lập quyền tối thiểu `contents: read`.
  - **Job `static-checks` (Build & Code Format):** Cài đặt .NET 8 SDK, khôi phục cache NuGet (`~/.nuget/packages` qua `actions/cache@v4`), chạy `dotnet restore Errify.sln`, `dotnet build Errify.sln --configuration Release --no-restore` (`TreatWarningsAsErrors=true`) và `dotnet format Errify.sln --verify-no-changes --no-restore --verbosity diagnostic`. Pipeline thất bại ngay nếu build lỗi, cảnh báo hoặc sai chuẩn `.editorconfig`.
  - **Job `unit-integration-tests` (Unit & Integration Tests):** Phụ thuộc `static-checks`, chạy toàn bộ `tests/Errify.Tests/Errify.Tests.csproj` (gồm kiến trúc Clean Architecture, bUnit, xUnit và Integration Tests dùng PostgreSQL Testcontainers + Respawn trên Docker của GitHub Actions runner), xuất kết quả `.trx` và upload artifact khi fail.
  - **Job `e2e-playwright-tests` (E2E Playwright & Docker Cache):** Phụ thuộc `static-checks`, tối ưu tốc độ bằng `docker/setup-buildx-action@v3` + `docker buildx bake` (cache layer Docker trên GitHub Actions `type=gha`), cache NuGet và cache browser Playwright (`~/.cache/ms-playwright`), dựng stack `docker compose up -d --no-build`, chờ `http://localhost:5000/health` và `http://localhost:5001/` trả `HTTP 200`, chạy `tests/Errify.Tests.E2E/Errify.Tests.E2E.csproj`, upload toàn bộ artifact lỗi khi fail (`retention-days: 14`), và luôn teardown `docker compose down -v --remove-orphans` với điều kiện `if: always()`.
- **Cơ chế thu vết lỗi E2E (`ErrifyE2EFixture.cs` & `GoldenPathJourneyTests.cs`):**
  - Hỗ trợ `ERRIFY_E2E_ARTIFACTS_DIR`, tự động ghi Playwright Tracing (`trace.zip` gồm screenshots/snapshots/sources), quay video (`videos/*.webm`), chụp ảnh màn hình toàn trang (`failure-screenshot.png`) và lưu `failure-diagnostics.txt` cùng `docker-compose.log` khi test thất bại; tự động dọn thư mục artifact nếu test pass để giữ sạch workspace.

### Verified (Kiểm chứng)
- **YAML & Anti-Flaky Check:** `.github/workflows/ci.yml` hợp lệ (`yaml.safe_load` OK); `tests/Errify.Tests.E2E/` có 0 lệnh `Task.Delay` / `Thread.Sleep`.
- **Static Checks & Unit/Integration Tests (trong `mcr.microsoft.com/playwright/dotnet:v1.49.0-jammy` do host chưa cài .NET SDK):** `dotnet build Errify.sln -c Release --no-restore` đạt **0 Warning / 0 Error**; `dotnet format Errify.sln --verify-no-changes --no-restore` **PASS** (exit code 0); `Errify.Tests` đạt **198/198 PASS** (Unit + Integration PostgreSQL Testcontainers, 15.3s).
- **Playwright E2E (`User_GoldenPath_Journey_ShouldSucceed` trên Docker Compose Stack):** **1/1 PASS** (18.9s), thư mục artifact tự dọn sạch khi pass và stack `docker compose down -v` dọn sạch hoàn toàn.

## [Phase 3 - Slice 3: End-to-End (E2E) Testing với Playwright & Golden Path] - 2026-11-26

### Added (Đã thêm)
- **P3-03 — Hạ tầng & Kịch bản E2E Playwright (`Errify.Tests.E2E` & `run-e2e.sh`):**
  - **Project `tests/Errify.Tests.E2E` (`Microsoft.Playwright` v1.49.0):** Tích hợp vào `Errify.sln`, thiết lập `ErrifyE2EFixture` tự động kiểm tra `/health` (`200`), seed 5 câu hỏi ngữ pháp `C2` lũy đẳng (`e2e-c2-01`..`e2e-c2-05`) qua Admin API JWT và khởi chạy Chromium headless với fake media device/stream (`--use-fake-device-for-media-stream`, `--use-fake-ui-for-media-stream`, quyền `microphone`).
  - **Script tự động hóa `run-e2e.sh`:** Dựng stack Docker Compose (`postgres`, `redis`, `backend-api`, `frontend-blazor`), chờ endpoint `/health` và `/` trả `HTTP 200`, build & cài đặt Playwright Chromium, thực thi bộ E2E và tự dọn container khi thoát qua `trap cleanup EXIT`.
  - **Kịch bản `User_GoldenPath_Journey_ShouldSucceed`:** Dùng hoàn toàn cơ chế auto-wait/assertion của Playwright (tuyệt đối không dùng `Task.Delay` hay `Thread.Sleep`), kiểm chứng trọn vẹn luồng người dùng thật trên trình duyệt headless: Trang chủ `/` -> Đăng ký Zero-PII `/register` -> Đăng nhập `/login` -> Dashboard (`0 XP`, `0 ngày`) -> Bắt đầu phiên luyện tập `/practice` (3 câu `C2`) -> Trả lời sai câu 1 -> Bấm "Gia sư AI giải thích" chờ luồng SSE gõ xong chữ -> Bấm Micro thu âm (`MediaRecorder` -> `POST /api/v1/audio/stt` -> điền `"She walks to school every morning."`) -> Hoàn thành câu 2 & 3 -> Về Dashboard xác nhận `Streak = 1`, `XP > 0`, Top lỗi sai đã ghi nhận -> Bấm "Ôn tập ngay" sang `/review` tạo hàng đợi cá nhân hóa và xác nhận Toast popup SignalR (`role="status"`, `aria-live="polite"`) xuất hiện thời gian thực.

### Fixed (Sửa lỗi tích hợp phát hiện qua E2E)
- **AdaptiveLearning Outbox (`DailyReviewQueueGeneratedEvent`):** Bổ sung `EnqueueIntegrationEvent` vào `IAdaptiveLearningUnitOfWork` / `AdaptiveLearningUnitOfWork` / `AdaptiveLearningDbContext` và phát `DailyReviewQueueGeneratedEvent` nguyên tử trong `GenerateDailyReviewCommandHandler` (`INV-16`).
- **Đồng bộ giá trị Enum Frontend/Backend (`Errify.Web/Models`):** Sửa `LearningSessionStatusView`, `SessionQuestionStatusView` (`LearningModels.cs`) và `DailyReviewQueueStatusView` (`AdaptiveLearningModels.cs`) khớp chuẩn giá trị số 1-based của tầng Domain (`1, 2, 3`), kèm test hồi quy trong `WebInv01GuardrailTests` và cập nhật mock trong `AuthCookieAndApiClientTests`.
- **Blazor Circuit `AuthCookieStore` DI Scoping (`Errify.Web/Program.cs` & `AuthCookieDelegatingHandler`):** Thay thế `AddHttpClient<IErrifyApiClient, ErrifyApiClient>` (vốn tách `AuthCookieDelegatingHandler` sang handler-pool scope riêng biệt và rò rỉ cookie giữa các user circuit) bằng một `SocketsHttpHandler` dùng chung + `IErrifyApiClient` scoped đúng theo Blazor Circuit để `AuthCookieStore` đồng bộ với `NotificationHubClient` & `CookieAuthenticationStateProvider`, đồng thời gia cố vòng đời `NotificationHubClient` (`UseCookies = false`, log kết nối, bỏ phụ thuộc `_cts.Token` cục bộ của `NotificationBell`).
- **MediaRecorder Timeslice (`audioRecorder.js`):** Bật `recorder.start(50)` và `hasAnyChunks()` để đồng bộ chắc chắn dữ liệu chunk trong trình duyệt headless không cần sleep.

### Verified (Kiểm chứng)
- **Playwright E2E Headless (`User_GoldenPath_Journey_ShouldSucceed`):** Chạy 2 lượt liên tiếp đều **PASS 1/1 (100%, ~12s & ~13s)** — không flaky test, 0 `Task.Delay`/`Thread.Sleep`.
- **Unit, bUnit, Architecture & Determinism (`Category=Unit`):** **189/189 PASS** (4s).
- **Build & Format:** `dotnet build Errify.sln`: **0 Warning / 0 Error**; `bash -n run-e2e.sh` hợp lệ.

## [Workflow & DevOps Governance: Git Branching, Worktree & Auto-Migration] - 2026-11-26

### Added (Đã thêm)
- **Quy trình Git & Cộng tác song song (`AGENTS.md` Mục 4):** Chuẩn hóa kỷ luật bắt buộc sau mỗi prompt/tác vụ: cập nhật `CHANGELOG.md`, tạo commit sạch với tiêu đề và nội dung rõ ràng theo Conventional Commits, tách nhánh riêng cho từng tính năng mới (`git checkout -b <type>/<short-name>`), dùng `git worktree` tách biệt cho các phiên làm việc song song để tránh ghi đè, và đẩy nhánh lên GitHub chờ merge.
- **Khởi chạy Container Development (`Errify.Api`):** Bổ sung tự động chạy `MigrateAsync()` cho toàn bộ 9 schema PostgreSQL khi `ASPNETCORE_ENVIRONMENT=Development` giúp dựng stack `docker compose` sẵn sàng ngay và nạp sẵn 10 câu hỏi ngữ pháp A1–A2 để kiểm thử.

### Verified (Kiểm chứng)
- `dotnet build Errify.sln --no-restore`: **0 Warning / 0 Error**; `dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build --filter Category=Unit --blame-hang-timeout 15s`: **188/188 PASS**; 4 container Docker (`postgres`, `redis`, `backend-api`, `frontend-blazor`) chạy ổn định (HTTP 200 tại `localhost:5000` và `localhost:5001`).

## [Phase 3 - Slice 2: Frontend Real-time Notifications (SignalR Client & Bell/Toast UI)] - 2026-11-26

### Added (Đã thêm)
- **P3-02 — Thông báo thời gian thực trên Blazor (`Errify.Web`):**
  - **SignalR Client Service (`INotificationHubClient` / `NotificationHubClient`):** Cài đặt `Microsoft.AspNetCore.SignalR.Client` (v8.0.11), khởi tạo `HubConnectionBuilder` kết nối tới `/hubs/notifications`, đính kèm cookie xác thực từ `AuthCookieStore` (tuyệt đối không lưu token vào `localStorage`/`sessionStorage`), bật `.WithAutomaticReconnect()`, phát C# event `OnNotificationReceived` và triển khai `IAsyncDisposable` dừng/hủy kết nối an toàn.
  - **REST API Client (`ErrifyApiClient`):** Bổ sung `GetNotificationsAsync` (`GET /api/v1/notifications`) và `MarkNotificationAsReadAsync` (`PATCH /api/v1/notifications/{id}/read`) cùng các view model tại `NotificationModels.cs`.
  - **UI Components & A11y (`NotificationBell.razor` & `ToastContainer.razor`):**
    - `NotificationBell.razor`: Gắn tại thanh header trong `MainLayout.razor`, hiển thị badge đỏ đếm thông báo chưa đọc, dropdown menu (`role="menu"` / `role="menuitem"`) nạp lịch sử từ Backend, hỗ trợ phím `Escape` đóng dropdown, tự động đánh dấu đã đọc và điều hướng tới `/review`, `/practice` hoặc `/`.
    - `ToastContainer.razor`: Popup góc phải sử dụng `role="status"` và `aria-live="polite"` (WCAG 2.1 AA), hiển thị tối đa 3 toast, tự ẩn sau 6 giây hoặc đóng thủ công; cả hai component đều triển khai `IAsyncDisposable` hủy đăng ký event listener và `CancellationTokenSource` triệt để, đồng thời ngắt SignalR khi đăng xuất.

### Verified (Kiểm chứng & Kiểm toán)
- **Unit, bUnit, Architecture & Determinism (`Category=Unit`):** **188/188 PASS** (gồm 4 test mới trong `NotificationUiBunitTests`: mock `INotificationHubClient` tăng badge real-time & đóng dropdown bằng phím `Escape`, bấm thông báo gọi `PATCH /read` & chuyển trang `/review`, `ToastContainer` chuẩn `role="status"` + `aria-live="polite"` + nút đóng, và `DisposeAsync()` giải phóng toàn bộ listener `SubscriberCount == 0`, cùng `CleanArchitectureTests`, `DeterminismTests` INV-10 và `WebInv01GuardrailTests` INV-01); `dotnet build Errify.sln` đạt **0 Warning / 0 Error**; `dotnet format --verify-no-changes` đạt chuẩn.
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1` — xác nhận không rò rỉ bộ nhớ / event listener, bảo toàn `INV-01`, `INV-10` và đạt chuẩn WCAG 2.1 AA).

## [Phase 3 - Slice 1: Module Notifications & SignalR Hub] - 2026-11-26

### Added (Đã thêm)
- **P3-01 — Module `Notifications` (Mảnh ghép module thứ 9 hoàn chỉnh):**
  - **Cross-Module Integration Event Contracts:** Bổ sung `DailyReviewQueueGeneratedEvent` (`Errify.AdaptiveLearning.Contracts`) và `StreakAtRiskEvent` (`Errify.Gamification.Contracts`) kế thừa `IIntegrationEvent`.
  - **Domain Layer (`Errify.Notifications.Domain`):** Triển khai Aggregate `NotificationRecord` (`Id`, `UserId`, `Title`, `Message`, `Type` [`System`, `Gamification`, `AdaptiveLearning`], `IsRead`, `CreatedAtUtc`, `ReadAtUtc`) với `Create(...)` kiểm định chặt và `MarkAsRead(...)` lũy đẳng (`INV-10` dùng `TimeProvider`).
  - **Application Layer & Inbox Consumers (`Errify.Notifications.Application`):** Thuần túy không phụ thuộc EF Core hay SignalR (`CleanArchitectureTests` siết chặt cấm cả `Microsoft.AspNetCore` & `Microsoft.AspNetCore.SignalR` ở Domain/Application); triển khai `INotificationRepository`, `INotificationUnitOfWork`, `IRealTimeNotificationSender`, `GetUserNotificationsQuery`, `MarkNotificationAsReadCommand`, cùng hai consumer `DailyReviewQueueGeneratedEventHandler` và `StreakAtRiskEventHandler` (lưu DB + đẩy real-time).
  - **Infrastructure Layer (`Errify.Notifications.Infrastructure`):** Triển khai `NotificationDbContext` (schema `notifications`, bảng `notification_records`, concurrency token `xmin`, migration `20261126000002_InitialNotifications`), `NotificationHub` (`[Authorize]`, `/hubs/notifications`), `SubClaimUserIdProvider` (ánh xạ chuẩn claim `"sub"` khi `MapInboundClaims = false`), và `SignalRRealTimeNotificationSender` (`Clients.User(userId).SendAsync("ReceiveNotification", ...)`).
  - **API & Auth Dual-Channel (`Errify.Api`):** Mở `GET /api/v1/notifications` và `PATCH /api/v1/notifications/{id}/read`, cấu hình `JwtBearerEvents.OnMessageReceived` hỗ trợ cả HttpOnly Cookie lẫn query string `?access_token=...` cho kết nối WebSocket `/hubs/notifications`, đăng ký Idempotent Inbox Handlers (`INV-16`).

### Verified (Kiểm chứng & Kiểm toán)
- **Unit, Architecture & Determinism (`Category=Unit`):** **184/184 PASS** (gồm 5 test mới trong `NotificationsModuleTests`: Domain invariants/idempotency, mock `IRealTimeNotificationSender` cho `DailyReviewQueueGeneratedEventHandler` & `StreakAtRiskEventHandler`, `GetUserNotifications`/`MarkNotificationAsRead`, `SubClaimUserIdProvider`, cùng `CleanArchitectureTests` siết cấm `SignalR` ở Domain/Application và `DeterminismTests` INV-10); `dotnet build Errify.sln` đạt **0 Warning / 0 Error** trên toàn bộ 40 project.
- **Integration Tests (`Category=Integration` — PostgreSQL 16 Testcontainers + Respawn):** **9/9 PASS** (gồm `NotificationsApiAndOutboxTests`: xác thực `401` ẩn danh cho REST & SignalR `/hubs/notifications/negotiate`, Cookie + `?access_token` SignalR negotiate `200`, Inbox idempotency `INV-16`, `GET /api/v1/notifications`, IDOR `PATCH /{id}/read` trả `404`, và đánh dấu đã đọc `200 OK` lưu PostgreSQL thật).
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1` — xác nhận SignalR cô lập hoàn toàn tại Infrastructure/Host, `INV-10` & `INV-16` đạt chuẩn).

## [Phase 2 - Slice 7: Frontend Audio Recording (MediaRecorder & bUnit)] - 2026-11-26

### Added (Đã thêm)
- **P2-07 — Thu âm Micro & Nhận diện Giọng nói trên Blazor (`Errify.Web`):**
  - **JS Interop an toàn (`audioRecorder.js`):** Sử dụng `navigator.mediaDevices.getUserMedia({ audio: true })` và `MediaRecorder` tách biệt theo `recorderId`, gom Blob chuyển về byte array cho C#, luôn dừng toàn bộ `MediaStreamTrack` (`stream.getTracks().forEach(t => t.stop())`) và xóa phiên khi `stop()` hoặc `dispose()`.
  - **STT Client (`ErrifyApiClient.TranscribeSpeechAsync`):** Gửi `MultipartFormDataContent` chứa tệp thu âm tới `POST /api/v1/audio/stt` và nhận `TranscribedSpeechViewModel`.
  - **Microphone Component (`MicButton.razor`):** Hỗ trợ đầy đủ trạng thái `Idle`, `Requesting`, `Recording` (hiệu ứng CSS pulse đỏ), `Processing` (spinner), `Error`, và `Unsupported` (Graceful Degradation tự vô hiệu hóa nút kèm `[role="alert"]` khi trình duyệt không hỗ trợ hoặc từ chối quyền Micro), hỗ trợ bàn phím + `@onkeydown:stopPropagation` và triển khai `IAsyncDisposable` dọn dẹp JS Interop + `CancellationTokenSource`.
  - **Tích hợp UI:** Gắn `MicButton` vào `Practice.razor` (thu âm điền vào ô văn bản thụ động `INV-01`) và `AiTutorChat.razor` (thu âm đặt câu hỏi cho Gia sư AI).

### Verified (Kiểm chứng & Kiểm toán)
- **Unit, bUnit, Architecture & Determinism (`Category=Unit`):** **179/179 PASS** (gồm 5 test mới trong `MicButtonBunitTests`: upload multipart STT, chu trình Start/Stop chuyển trạng thái, Graceful Degradation không hỗ trợ/cấm quyền, `Dispose` dọn dẹp JS Interop chống memory leak, và rào chắn `INV-01`, cùng `CleanArchitectureTests` và `DeterminismTests` INV-10); `dotnet build Errify.sln` đạt **0 Warning / 0 Error**.
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1` — xác nhận không rò rỉ bộ nhớ JS Interop / MediaStream, bảo vệ trọn vẹn `INV-01` và `INV-10`).

## [Phase 2 - Slice 6: Speech-to-Text (Whisper AI & Multipart Security)] - 2026-11-26

### Added (Đã thêm)
- **P2-06 — Speech-to-Text (STT) qua Whisper AI (`AIIntegration` & `Errify.Api`):**
  - **Application Layer (`Errify.AIIntegration.Application`):** Bổ sung `IAiSpeechToTextGenerator` (`TranscribeAsync`) và `TranscribeSpeechCommand` kiểm định chặt dung lượng tối đa 5 MB cùng danh sách phần mở rộng / MIME type âm thanh hợp lệ (`mp3`, `wav`, `webm`, `m4a`, `ogg`), tuyệt đối không tham chiếu `IFormFile` hay logic parse `multipart/form-data`.
  - **Infrastructure Layer (`Errify.AIIntegration.Infrastructure`):** Triển khai `OpenAiSpeechToTextGenerator` (`whisper-1`, bọc Polly Retry/Circuit Breaker/Timeout) và `FakeAiSpeechToTextGenerator` cho môi trường Dev (`UseRealAi: false`).
  - **API Endpoint (`Errify.Api`):** Mở endpoint xác thực `POST /api/v1/audio/stt` nhận `multipart/form-data`, kiểm tra ranh giới kích thước/định dạng sớm và phản hồi `TranscribedSpeechDto` hoặc lỗi chuẩn RFC 7807 `400 Bad Request`.

### Verified (Kiểm chứng & Kiểm toán)
- **Unit, Architecture & Determinism (`Category=Unit`):** **174/174 PASS** (gồm 4 test mới trong `AiSpeechToTextTests`: Polly Retry 500 -> 200 cho Whisper STT, mock `IFormFile` hợp lệ / quá 5 MB / sai MIME, HTTP 200 transcript, và HTTP 400 `ProblemDetails`, cùng `CleanArchitectureTests` và `DeterminismTests` INV-10); `dotnet build Errify.sln` đạt **0 Warning / 0 Error**.
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1` — bảo toàn ranh giới `Application`/`Domain` không bị rò rỉ `multipart/form-data` và bảo vệ `INV-10`).

## [Phase 2 - Slice 5: Frontend Audio / TTS Integration] - 2026-11-26

### Added (Đã thêm)
- **P2-05 — Tích hợp phát âm thanh HTML5 TTS (`Errify.Web`):**
  - **Audio Component (`TtsPlayer.razor`):** Triển khai nút loa sử dụng thẻ `<audio>` HTML5 trỏ trực tiếp tới `/api/v1/audio/tts?text={encoded}&voice={voice}` (tận dụng tự động `HttpOnly` Cookie và trình duyệt cache qua `ETag` 304). Hỗ trợ đầy đủ trạng thái `Idle`, `Loading` (spinner), `Playing` (sóng âm xanh ngọc) và `Error` (`role="alert"`), cùng `IAsyncDisposable` gọi `errifyAudio.stop` chống memory leak JS Interop.
  - **Tích hợp Màn hình Học tập & Gia sư AI:** Gắn `TtsPlayer` bên cạnh câu hỏi và trong khối giải thích tại `Practice.razor` (`@onkeydown:stopPropagation` ngăn phím `Enter` trên nút loa nộp nhầm đáp án), đồng thời hiển thị nút **"Đọc đoạn này"** tại `AiTutorChat.razor` ngay sau khi AI stream hoàn tất.
  - **Trợ năng WCAG 2.1 AA:** Hỗ trợ focus bằng `Tab`, kích hoạt bằng `Enter`/`Space`, `aria-label`, `aria-pressed` và `aria-busy`.

### Verified (Kiểm chứng & Kiểm toán)
- **Unit, bUnit, Architecture & Determinism (`Category=Unit`):** **170/170 PASS** (gồm 4 test mới trong `TtsPlayerBunitTests`: URL-encoding chuẩn, chuyển trạng thái `onplay`/`onended`, lỗi `onerror` -> `role="alert"`, và rào chắn `IAsyncDisposable`/A11y, cùng `CleanArchitectureTests` và `DeterminismTests` INV-10); `dotnet build Errify.sln` đạt **0 Warning / 0 Error**.
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1` — xác nhận không rò rỉ dữ liệu `INV-01`, không rò rỉ JS Interop và đạt chuẩn A11y).

## [Phase 2 - Slice 4: TTS Audio, Redis Caching & ETag 304] - 2026-11-26

### Added (Đã thêm)
- **P2-04 — Text-to-Speech (TTS), Caching Decorator & HTTP 304 ETag:**
  - **Application Layer (`Errify.AIIntegration.Application`):** Bổ sung `IAiAudioGenerator`, `AudioKeyHasher` (SHA-256 trên `voiceMode:text`) và `SynthesizeSpeechQuery` hoàn toàn thuần túy, không tham chiếu bất kỳ chi tiết hạ tầng Redis hay `IDistributedCache`.
  - **Infrastructure & Decorator Caching (`Errify.AIIntegration.Infrastructure`):** Triển khai `OpenAiAudioGenerator` (`tts-1`, bọc Polly Retry/Circuit Breaker/Timeout), `FakeAiAudioGenerator` (môi trường Dev), và Decorator `CachedAiAudioGenerator` lưu trữ mảng byte MP3 vào `IDistributedCache` (Redis `StackExchangeRedis` hoặc Memory fallback) với TTL 30 ngày.
  - **API Endpoint (`Errify.Api`):** Mở endpoint xác thực `GET /api/v1/audio/tts` (query `text`, `voice`) trả về `audio/mpeg`, gắn `ETag` theo Cache Key và trả `HTTP 304 Not Modified` khi khớp header `If-None-Match`.

### Verified (Kiểm chứng & Kiểm toán)
- **Unit, Architecture & Determinism (`Category=Unit`):** **166/166 PASS** (gồm 4 test mới trong `AiAudioTtsTests`: Decorator miss/hit không gọi HTTP ở lần 2, Polly Retry 500 -> 200, `audio/mpeg` + `ETag` + `304 Not Modified`, và HTTP 400 `ProblemDetails`, cùng `CleanArchitectureTests` và `DeterminismTests` INV-10); `dotnet build Errify.sln` đạt **0 Warning / 0 Error**.
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1` — bảo toàn ranh giới Application không rò rỉ hạ tầng caching và tính tất định `INV-10`).

## [Phase 2 - Slice 3: Frontend AI Tutor Integration (SSE & bUnit)] - 2026-11-26

### Added (Đã thêm)
- **P2-03 — Tích hợp UI Streaming Gia sư AI (`Errify.Web`):**
  - **SSE Streaming Client (`ErrifyApiClient`):** Bổ sung `StreamTutorChatAsync` gọi `POST /api/v1/tutor/chat` sử dụng `HttpCompletionOption.ResponseHeadersRead`, đọc luồng nguyên bản qua `StreamReader`, bóc tách chuẩn SSE `data:` tới `[DONE]` và trả về `IAsyncEnumerable<string>`.
  - **Markdown & Chat UI (`AiTutorChat.razor` + `Practice.razor`):** Cài đặt `Markdig` kèm `SafeMarkdownRenderer` (`.DisableHtml()` chống XSS), nút CTA **"Gia sư AI giải thích"** chỉ xuất hiện sau khi Backend chấm sai (`INV-01`), hiển thị hiệu ứng gõ phím theo từng chunk, hỗ trợ hỏi tiếp và nút dừng trả lời.
  - **Trợ năng WCAG 2.1 AA & Chống Memory Leak:** Bổ sung `tutorScroll.js` tự động cuộn mượt, thẻ ẩn `aria-live="polite"` chỉ phát thông báo cho Screen Reader khi luồng hoàn tất (tránh đọc ngắt quãng từng chữ), và triển khai `IDisposable` hủy + giải phóng `CancellationTokenSource` cùng `StreamReader` ngay khi đóng hoặc rời câu hỏi.

### Verified (Kiểm chứng & Kiểm toán)
- **Unit, bUnit, Architecture & Determinism (`Category=Unit`):** **162/162 PASS** (gồm 5 test mới trong `AiTutorChatBunitTests`: SSE `ResponseHeadersRead`, bUnit stream Markdown + `aria-live`, ngắt stream giữa chừng vẫn giữ text + hiện `role="alert"`, `Dispose()` hủy ngay `CancellationToken`, và rào chắn `INV-01`); `dotnet build Errify.sln` đạt **0 Warning / 0 Error**.
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1` — xác nhận không rò rỉ bộ nhớ vòng lặp stream, bảo toàn `INV-01` và `INV-10`).

## [Phase 2 - Slice 2: Interactive AI Tutor (Streaming SSE)] - 2026-11-26

### Added (Đã thêm)
- **P2-02 — Interactive AI Tutor & Multi-Module Context Streaming:**
  - **Cross-Module Contracts & Gateways:** Bổ sung `IUserProfileGateway` (`Errify.UserProfile.Contracts`) + `UserProfileGateway` lấy `ToneMode` & `ExplanationLanguage`, mở rộng `IQuestionBankGateway` với `GetTutorContextAsync`, và kết hợp `IErrorAnalysisGateway` để gom ngữ cảnh từ 3 module hoàn toàn qua `.Contracts` (`IDispatcher`).
  - **Dynamic System Prompt & Handler (`Errify.AIIntegration.Application`):** Triển khai `TutorPromptBuilder` điều chỉnh linh hoạt phong cách gia sư (`Gentle`, `Strict`, `Direct`) theo ngôn ngữ giải thích và lịch sử lỗi sai của học viên; triển khai `StreamTutorChatQuery` + `StreamTutorChatQueryHandler` trả về `IAsyncEnumerable<string>`.
  - **Streaming Client & SSE API (`Errify.AIIntegration.Infrastructure` & `Errify.Api`):** Triển khai `OpenAiTutorStreamingClient` (`stream: true`, đọc delta SSE), `FakeAiTutorStreamingClient` (Dev/Local khi `UseRealAi: false`), và endpoint xác thực `POST /api/v1/tutor/chat` phát Server-Sent Events (`text/event-stream`).

### Verified (Kiểm chứng & Kiểm toán)
- **Unit, Architecture & Determinism (`Category=Unit`):** **157/157 PASS** (bao gồm `AiTutorStreamingTests` mock `IAsyncEnumerable`, `TutorPromptBuilder` đa `ToneMode`, `OpenAiTutorStreamingClient` SSE và `POST /api/v1/tutor/chat`, cùng `CleanArchitectureTests` và `DeterminismTests` INV-10); `dotnet build Errify.sln` đạt **0 Warning / 0 Error**.
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1` — bảo toàn ranh giới đa module qua `.Contracts` và tính tất định `INV-10`).

## [Phase 2 - Slice 1: AIIntegration (Real LLM & Polly Resilience)] - 2026-11-26

### Added (Đã thêm)
- **P2-01 — Module `AIIntegration` & Cắm nóng Provider LLM thật:**
  - **Cross-Module Contract (`Errify.QuestionBank.Contracts`):** Bổ sung `IAiQuestionGeneratorContract`, `AiQuestionGenerationContractRequest`, `AiGeneratedQuestionContract` và `AiQuestionOptionContract` giúp `AIIntegration` chỉ phụ thuộc tầng `.Contracts`, không chạm `Domain`/`Application` của `QuestionBank`.
  - **Infrastructure & Polly Resilience (`Errify.AIIntegration.Infrastructure`):** Triển khai `OpenAiQuestionGenerator`, `AiIntegrationOptions` (đọc khóa API từ biến môi trường / User Secrets, tuyệt đối không hard-code), `QuestionGenerationPromptBuilder` (ép JSON có cấu trúc tiếng Anh/Việt) và `LlmQuestionJsonParser` (fallback tất định khi LLM trả JSON lỗi). Tích hợp `Microsoft.Extensions.Http.Resilience` (Polly Retry cấp số nhân không jitter cho HTTP 5xx/429/408, Circuit Breaker và Timeout).
  - **Cắm nóng qua cấu hình (`AiOptions:UseRealAi`):** Bổ sung `ContractBackedAiQuestionGenerator` trong `Errify.QuestionBank.Infrastructure` và nối dây tại `Errify.Api/Program.cs` + `appsettings.json` (`UseRealAi: false` mặc định cho Dev/Local, bật `true` sẽ chuyển sang `OpenAiQuestionGenerator`).

### Verified (Kiểm chứng & Kiểm toán)
- **Unit, Architecture & Determinism (`Category=Unit`):** **153/153 PASS** (bao gồm `OpenAiQuestionGeneratorTests` mock HTTP 200/429/500 & xác minh Retry Polly không gọi API thật, `CleanArchitectureTests` và `DeterminismTests` INV-10); `dotnet build Errify.sln` đạt **0 Warning / 0 Error**.
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1` — bảo toàn ranh giới Clean Architecture và tính tất định `INV-10`).

## [Phase 1 - Slice 7: Frontend Web (Blazor)] - 2026-11-26

### Added (Đã thêm)
- **P1-10 — Blazor Web App (`Errify.Web`) & Core Learning UI (Slice 7):**
  - **Security & Cookie Auth State:** Triển khai `AuthCookieStore`, `AuthCookieDelegatingHandler` và `CookieAuthenticationStateProvider` quản lý `errify_access_token` / `errify_refresh_token` (`HttpOnly` Cookie) phía server theo Blazor circuit (tuyệt đối không lưu token vào `localStorage`/`sessionStorage`), tự động refresh khi nhận HTTP 401.
  - **Zero-PII Auth & RFC 7807 Error UX:** Triển khai `ErrifyApiClient` (đọc chuẩn RFC 7807 `ProblemDetails` kèm `errorCode`, `correlationId`, `errors`), component `ProblemAlert` (`role="alert"`), cùng trang `Login` (`/login`) và `Register` (`/register` Zero-PII).
  - **Dashboard & Gamification Hub:** Triển khai `Home` (`/`) hiển thị thanh tiến trình XP (`role="progressbar"`), chuỗi ngày học Streak (`CurrentStreak`/`HighestStreak`), danh sách Top lỗi sai từ `ErrorAnalysis`, và nút CTA **"Ôn tập ngay"** kết nối trực tiếp tới hàng đợi `AdaptiveLearning` (`/review`).
  - **Core Learning Engine UI (`Practice` `/practice`):** Hiển thị câu hỏi và đáp án hoàn toàn thụ động (`INV-01`: chấm điểm và hiển thị Xanh/Đỏ + `ExplanationVi` chỉ sau khi Backend phản hồi), hỗ trợ đầy đủ phím tắt `1`–`4` chọn đáp án, `Enter` để gửi/tiếp tục, `role="radiogroup"`, `role="radio"`, `aria-label`, `aria-live` và skip-link chuẩn WCAG 2.1 AA.

### Verified (Kiểm chứng & Nghiệm thu)
- **Unit, Architecture, Determinism & Web Guardrails (`Category=Unit`):** **147/147 PASS** (gồm `WebInv01GuardrailTests`, `AuthCookieAndApiClientTests`, `CleanArchitectureTests`, `DeterminismTests` INV-10), `dotnet build Errify.sln` đạt **0 Warning / 0 Error** trên toàn bộ 40 project.
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1` — bảo toàn ranh giới `INV-01`, `INV-10`, và chuẩn A11y WCAG 2.1 AA).

## [Phase 1 - Slice 6: Gamification] - 2026-11-26

### Added (Đã thêm)
- **P1-09 — Module `Gamification` & Outbox Completion Event (Slice 6):**
  - **Cross-Module Event:** Bổ sung `LearningSessionCompletedIntegrationEvent` (`Errify.Learning.Contracts`) phát qua Outbox từ `SubmitAnswerCommandHandler` khi `LearningSession` chuyển trạng thái `Completed`.
  - **Domain Layer:** Triển khai Aggregate `GamificationProfile` (`TotalXp`, `CurrentStreak`, `HighestStreak`, `LastActiveDateUtc`) với `AwardXp` (`XpPerCorrectAnswer = 10`) và `UpdateStreak(DateTimeOffset now)` so sánh theo ngày lịch UTC (`DateOnly.DayNumber`), xử lý cùng ngày / ngày kế tiếp / mất chuỗi (>1 ngày) / dữ liệu trễ thứ tự.
  - **Application & Inbox (`INV-16`):** Triển khai `LearningSessionCompletedIntegrationEventHandler` bọc trong `IdempotentNotificationHandler` (tính XP & cập nhật streak qua `TimeProvider.GetUtcNow()` — `INV-10`) và `GetMyGamificationProfileQuery`.
  - **Infrastructure & API:** Triển khai `GamificationDbContext` (schema `gamification`, concurrency token `xmin`, unique `user_id`), migration `20261126000001_InitialGamification`, và endpoint `GET /api/v1/gamification/me` yêu cầu xác thực JWT.

### Verified (Kiểm chứng & Nghiệm thu)
- **Unit, Architecture & Determinism (`Category=Unit`):** **138/138 PASS** (gồm `CleanArchitectureTests`, `DeterminismTests` INV-10, `GamificationDomainAndApplicationTests`), `dotnet build` 0 Warning/0 Error trên toàn bộ 40 project.
- **Integration Tests (`Category=Integration` — PostgreSQL 16 Testcontainers + Respawn):** **8/8 PASS** trên toàn bộ Slices 1–6 (gồm `GamificationOutboxFlowTests.EndToEnd_CompleteLearningSession_OutboxProcessor_IdempotentInbox_UpdatesXpAndStreak`).
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1`).

## [Phase 1 - Slice 5: AdaptiveLearning] - 2026-11-26

### Added (Đã thêm)
- **P1-08 — Module `AdaptiveLearning` & Cross-Module Gateways (Slice 5):**
  - **Contracts & Gateways:** Bổ sung `IErrorAnalysisGateway` (`Errify.ErrorAnalysis.Contracts`) + `ErrorAnalysisGateway` truy vấn Top N lỗi sai của user; mở rộng `IQuestionBankGateway` (`Errify.QuestionBank.Contracts`) với `GetRandomQuestionsByPatternAsync` chọn ngẫu nhiên câu hỏi theo `ErrorPatternCode` qua `IRandom` (`INV-10`).
  - **Domain Layer:** Triển khai Aggregate `DailyReviewQueue` (`UserId`, `Date`, `Status` [`Pending`, `Completed`], `CreatedAtUtc`) và Entity `ReviewItem` (`QueueId`, `ErrorPatternCode`, `QuestionId`, `OrderIndex`) với đóng gói `private set`.
  - **Application Layer:** Triển khai `GenerateDailyReviewCommand` (lấy Top 3 mã lỗi từ `IErrorAnalysisGateway`, phân bổ 10–15 câu hỏi không trùng lặp theo 3 mã lỗi từ `IQuestionBankGateway`, idempotent theo ngày) và `GetTodayReviewQueueQuery`.
  - **Infrastructure & API:** Triển khai `AdaptiveLearningDbContext` (schema `adaptive_learning`, concurrency token `xmin`, unique `(user_id, review_date)`), migration `20261126000001_InitialAdaptiveLearning`, và nhóm endpoint `/api/v1/adaptive-learning/daily-reviews` (`POST /generate`, `GET /today`) yêu cầu xác thực JWT.

### Security & Invariants (Bảo mật & Bất biến)
- **Cross-Module Isolation:** `Errify.AdaptiveLearning.Application` chỉ tham chiếu `Errify.ErrorAnalysis.Contracts` và `Errify.QuestionBank.Contracts`, tuyệt đối không chạm DB hoặc tầng nội bộ của module khác.
- **INV-01 (Dumb Client):** `DailyReviewQueueDto` và `DailyReviewItemDto` chỉ chứa nội dung câu hỏi và lựa chọn, không làm lộ `IsCorrect` hay `ExplanationVi`.

### Verified (Kiểm chứng & Nghiệm thu)
- **Unit, Architecture & Determinism (`Category=Unit`):** **133/133 PASS** (gồm `CleanArchitectureTests`, `DeterminismTests` INV-10, `AdaptiveLearningDomainAndApplicationTests`), `dotnet build` 0 Warning/0 Error trên toàn bộ 40 project.
- **Integration Tests (`Category=Integration` — PostgreSQL 16 Testcontainers + Respawn):** **7/7 PASS** trên toàn bộ Slices 1–5 (gồm `AdaptiveLearningDailyReviewTests.EndToEnd_SeedErrorsAndQuestions_GenerateDailyReview_VerifyTargetedQuestionsAndGetToday`).
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1`).

## [Phase 1 - Slice 4: ErrorAnalysis] - 2026-11-26

### Added (Đã thêm)
- **P1-07 — Module `ErrorAnalysis` (Slice 4):**
  - **Domain Layer:** Triển khai Aggregate `UserErrorRecord` (`UserId`, `ErrorPatternCode`, `FailedCount`, `LastFailedAtUtc`, `CreatedAtUtc`) sử dụng `TaxonomyValidation` (`INV-18`: bắt buộc chuẩn `UPPER_SNAKE_CASE`, cấm tuyệt đối `UNCLASSIFIED`).
  - **Application Layer:** Triển khai `QuestionFailedIntegrationEventHandler` tiêu thụ `QuestionFailedIntegrationEvent` từ `Errify.Learning.Contracts` (ghi nhận/cộng dồn `FailedCount` và cập nhật `LastFailedAtUtc` qua `TimeProvider`), cùng `GetMyErrorAnalysisQuery` trả về thống kê lỗi sắp xếp giảm dần theo `FailedCount` và làm giàu tên tiếng Việt/Anh từ `StarterTaxonomyV1`.
  - **Infrastructure Layer:** Triển khai `ErrorAnalysisDbContext` (schema `error_analysis`, concurrency token `xmin`, unique index `(user_id, error_pattern_code)`), migration `20261126000001_InitialErrorAnalysis`, `UserErrorRecordRepository` và `ErrorAnalysisUnitOfWork`.
  - **API & Inbox Pattern (`INV-16`):** Đăng ký `QuestionFailedIntegrationEventHandler` qua `AddIdempotentNotificationHandler` (Inbox nguyên tử) và mở endpoint `GET /api/v1/error-analysis/me` yêu cầu xác thực JWT.

### Verified (Kiểm chứng & Nghiệm thu)
- **Unit, Architecture & Determinism (`Category=Unit`):** **127/127 PASS** (gồm `CleanArchitectureTests`, `DeterminismTests` INV-10, `ErrorAnalysisDomainAndApplicationTests` INV-18), `dotnet build` 0 Warning/0 Error trên toàn bộ 40 project.
- **Integration Tests (`Category=Integration` — PostgreSQL 16 Testcontainers + Respawn):** **6/6 PASS** (gồm `ErrorAnalysisOutboxFlowTests.EndToEnd_SubmitWrongAnswers_OutboxProcessor_IdempotentInbox_GetMyErrorAnalysisSorted` kiểm chứng đầy đủ luồng Register -> Start Session -> Submit Answer sai -> `OutboxProcessor` -> `IdempotentNotificationHandler` Inbox -> `GET /api/v1/error-analysis/me` cùng toàn bộ Slice 1–3).
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1`).

## [Phase 1 - Slice 3: Learning] - 2026-11-26

### Added (Đã thêm)
- **P1-05 & P1-06 — Module `Learning` & Cross-Module Contracts (Slice 3):**
  - **Contracts:** Bổ sung `IQuestionBankGateway` (`Errify.QuestionBank.Contracts`) cho phép lấy câu hỏi ngẫu nhiên qua `IRandom` (`INV-10`), nạp nội dung đề bài an toàn và chấm đáp án độc lập schema; bổ sung `QuestionFailedIntegrationEvent` (`Errify.Learning.Contracts`).
  - **Domain Layer:** Triển khai Aggregate `LearningSession`, Entity `SessionQuestion`, các enum `LearningSessionStatus` (`Active`, `Completed`) và `SessionQuestionStatus` (`Pending`, `Correct`, `Incorrect`) với đóng gói `private set` và kiểm soát hoàn tất phiên học tự động.
  - **Application Layer:** Triển khai `StartSessionCommand`, `SubmitAnswerCommand` (ghi `QuestionFailedIntegrationEvent` kèm `ErrorPatternCodes` vào Outbox cùng transaction khi trả lời sai — `INV-16`), và `GetLearningSessionQuery` (kiểm tra quyền sở hữu chống IDOR).
  - **Infrastructure Layer:** Triển khai `LearningDbContext` (schema `learning`, concurrency token `xmin`, ánh xạ `public.outbox_messages`), migration `20261126000001_InitialLearning`, `LearningSessionRepository` và `LearningUnitOfWork`.
  - **Learning API:** Triển khai nhóm endpoint `/api/v1/learning/sessions` (`POST /`, `GET /{id}`, `POST /{id}/questions/{questionId}/submit`) yêu cầu xác thực JWT.

### Security & Invariants (Bảo mật & Bất biến)
- **INV-01 (Dumb Client / Anti-Leakage):** `LearningSessionDto`, `SessionQuestionDto`, `LearnerAnswerOptionDto` và response JSON của `POST /api/v1/learning/sessions` / `GET /api/v1/learning/sessions/{id}` tuyệt đối không chứa `IsCorrect`, `CorrectAnswer`, `ExplanationVi` hay `ErrorPatternCodes`.
- **Cross-Module Isolation:** `Errify.Learning.Application` chỉ giao tiếp với `QuestionBank` qua `Errify.QuestionBank.Contracts` (`IQuestionBankGateway`), không tham chiếu nội bộ DB/Domain của module khác.

### Verified (Kiểm chứng & Nghiệm thu)
- **Unit, Architecture & Determinism (`Category=Unit`):** **122/122 PASS** (gồm `CleanArchitectureTests`, `DeterminismTests` INV-10, `LearningDomainAndApplicationTests` INV-01), `dotnet build` 0 Warning/0 Error trên toàn bộ 40 project.
- **Integration Tests (`Category=Integration` — PostgreSQL 16 Testcontainers + Respawn):** **5/5 PASS** (gồm `LearningSessionTests.EndToEnd_RegisterLearner_StartSession_AntiLeakage_Idor_SubmitWrongAndRight_OutboxEvent` cùng toàn bộ `AuthAndUserProfileTests` và `QuestionBankAdminTests`).
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1`).

## [Phase 1 - Slices 1 & 2 Complete] - 2026-11-26

### Added (Đã thêm)
- **P1-02 & P1-03 & P1-04 — Module `QuestionBank` (Slice 2):**
  - **Domain Layer:** Triển khai Aggregate `Question`, Entity `AnswerOption`, Enum `ContentLevel` (A1–C2), `QuestionSource` (`Manual`, `JsonImport`, `AiGenerated`), Value Object `ErrorPatternCode` (chuẩn `UPPER_SNAKE_CASE`, cấm `UNCLASSIFIED`), đóng gói chặt qua `private set` và `TimeProvider` (`INV-10`).
  - **Application Layer:** Triển khai 3 luồng nạp dữ liệu (`CreateQuestionCommand`, `ImportQuestionsCommand` hỗ trợ upsert lũy đẳng theo `ExternalKey` với JSON array/wrapper, `GenerateQuestionsCommand`) và 2 query quản trị (`GetAdminQuestionByIdQuery`, `ListAdminQuestionsQuery`); cô lập AI qua interface `IAiQuestionGenerator`.
  - **Infrastructure Layer:** Triển khai `QuestionBankDbContext` (schema `question_bank`, migration `20261126000001_InitialQuestionBank`), `QuestionRepository`, `QuestionBankUnitOfWork`, và `FakeAiQuestionGenerator` (`ProviderName = "FakeAiProvider"`) trả về dữ liệu giả lập tất định.
  - **Admin API:** Triển khai nhóm endpoint `/api/v1/admin/questions` (`POST /`, `POST /import`, `POST /generate`, `GET /`, `GET /{id}`) bảo vệ bởi policy `AdminOnly` (`RoleClaimType = "role"`).

### Security & Invariants (Bảo mật & Bất biến)
- **Xác nhận Slice 1 (`Identity`):** Không rò rỉ `VerificationToken` tại `POST /api/v1/auth/register` (`INV-01`); cơ chế Optimistic Concurrency `xmin` + `ConcurrencyConflictException` phản hồi HTTP `409 Conflict` chuẩn RFC 7807 được xác minh trực tiếp trên PostgreSQL 16.
- **Cô lập AI & Quyền quản trị:** `FakeAiQuestionGenerator` chỉ nằm tại tầng `Infrastructure`, không rò rỉ logic AI sang `Errify.Api`; mọi endpoint quản trị câu hỏi đều yêu cầu JWT hợp lệ có role `Admin`.

### Verified (Kiểm chứng & Nghiệm thu)
- **Unit, Architecture & Determinism (`Category=Unit`):** **114/114 PASS** (gồm `CleanArchitectureTests`, `DeterminismTests` INV-10, `IdentityDomainAndApplicationTests`, `QuestionBankDomainAndApplicationTests`), `dotnet build` 0 Warning/0 Error trên toàn bộ 40 project.
- **Integration Tests (`Category=Integration` — PostgreSQL 16 Testcontainers + Respawn):** **4/4 PASS**:
  - `AuthAndUserProfileTests.EndToEnd_Register_OutboxProfileCreation_Verify_Lockout_Login_Settings_RefreshReuse_Logout_And_Idor`
  - `AuthAndUserProfileTests.Refresh_WhenConcurrentUpdateTriggersPostgresXminConflict_Returns409ProblemDetailsAndPreservesCookies`
  - `QuestionBankAdminTests.AdminQuestions_ShouldRequireAuthenticationAndAdminRole`
  - `QuestionBankAdminTests.EndToEnd_AdminCreate_ImportIdempotent_AiGenerate_And_QueryFromPostgres`
- **Agent 4 Gatekeeper Verdict:** **PASS / APPROVE** (`0 P0`, `0 P1`).

## [Phase 1 - Slice 1: Identity & UserProfile] - 2026-11-26

### Added (Đã thêm)
- **P1-01 & P1-02 — Module `Identity`:** Triển khai đầy đủ Domain (`User`, `RefreshToken`, `EmailVerificationToken`), Application (`Register`, `VerifyEmail`, `Login`, `RefreshToken`, `Logout` qua `IDispatcher`), và EF Core Infrastructure (schema `identity` kèm migration `20261126000001_InitialIdentity`, hash PBKDF2-SHA512, phát JWT/Refresh Token qua `TimeProvider`, cookie `HttpOnly; Secure; SameSite=Strict`, khóa tài khoản 15 phút sau 5 lần đăng nhập sai, Refresh Token Rotation & phát hiện reuse thu hồi toàn bộ family, phát `UserRegisteredIntegrationEvent` vào `outbox_messages` cùng transaction `INV-16`).
- **P1-04 — Module `UserProfile`:** Triển khai Domain (`UserProfile`, `UserSettings`, `UserPrivacySettings`, `ToneMode`, `DifficultyPreset`), handler idempotent `UserRegisteredIntegrationEventHandler` (qua Inbox) tự tạo hồ sơ mặc định (`vi`/`vi`/`Gentle`/`Easy`/`Asia/Ho_Chi_Minh`) với toàn bộ cờ riêng tư mặc định `false` (`INV-09`), migration schema `user_profile`, và các endpoint `/api/v1/users/me`, `/me/settings`, `/me/privacy` bảo vệ chống IDOR qua claim `sub`.
- **Integration Tests:** Bổ sung kiểm thử E2E trên PostgreSQL thật qua `Testcontainers.PostgreSql` (`AuthAndUserProfileTests`, 88/88 Unit + 2/2 Integration tests pass).

### Security (Bảo mật)
- **Ẩn `VerificationToken` khỏi API công khai:** Loại bỏ `VerificationToken` khỏi `RegisterResponse` và body `POST /api/v1/auth/register`, chuyển qua abstraction `IEmailVerificationNotifier`.
- **Optimistic Concurrency (`xmin`):** Cấu hình concurrency token `xmin` cho `User`, `RefreshToken`, `EmailVerificationToken`; ánh xạ `DbUpdateConcurrencyException` sang `ConcurrencyConflictException` và phản hồi HTTP `409 Conflict` chuẩn RFC 7807 `ProblemDetails` (giữ nguyên cookie hợp lệ khi xung đột tạm thời).

### Verified (Kiểm chứng & Nghiệm thu)
- **Agent 4 Gatekeeper Audit:** Đạt **PASS / APPROVE** (`0 P0`, `0 P1`; `dotnet build` 0 Warning/0 Error trên 40 project; `88/88` Unit tests + `2/2` PostgreSQL Integration tests pass; `dotnet format --verify-no-changes` đạt chuẩn).

## [Phase 0 - Foundation Complete] - 2026-11-26

### Added (Đã thêm)
- **P0-01 — Solution, Modular Monolith & Architecture Guardrails:** Khởi tạo `Errify.sln` với 40 project (SharedKernel, 9 module x 4 tầng Clean Architecture, `Errify.Api`, `Errify.Web`, `Errify.Tests`), `.editorconfig`, `Directory.Build.props` (`Nullable=enable`, `TreatWarningsAsErrors=true`), bộ `CleanArchitectureTests` (`NetArchTest.Rules`) và `DeterminismTests` (`INV-10`, quét cả `*.cs` lẫn `*.razor` và chặn `Random.Shared` ngoài `SystemRandom.cs`).
- **P0-03 & P0-04 — DevOps & Test Infrastructure:** Cấu hình `docker-compose.yml` (`postgres`, `redis`, `backend-api`, `frontend-blazor`), `Makefile`, `.gitignore`, `.dockerignore`, `Dockerfile` và `PostgresContainerFixture` (`Testcontainers.PostgreSql` + `Respawn` khởi tạo lười).
- **P0-05 — SharedKernel, Internal Dispatcher & RFC 7807:** Triển khai `Error`, `Result`/`Result<TValue>`, `DomainException`, `Entity`, `AggregateRoot`, `DomainEvent`, thư viện điều phối nội bộ không phụ thuộc ngoài `Errify.SharedKernel.Messaging` (`IDispatcher`/`Dispatcher`, thay thế hoàn toàn `MediatR`), và `GlobalExceptionHandler` (`IExceptionHandler` map `DomainException` -> HTTP 422 và unhandled exception -> HTTP 500 kèm `correlationId`, giấu stack trace).
- **P0-06 — Outbox / Inbox & Transaction Consistency (`INV-16`):** Triển khai `OutboxMessage` (kèm `RetryCount`), `InboxMessage`, `OutboxSaveChangesInterceptor` (chỉ `ClearDomainEvents()` tại `SavedChanges`/`SavedChangesAsync` và bảo toàn events khi lỗi), `OutboxProcessor` (cô lập `AsyncServiceScope` từng message, giới hạn `MaxRetries`), `EfCoreInboxStore` (`TryClaimAsync` nguyên tử trên unique index `(message_id, handler_name)`), và `IdempotentNotificationHandler`.
- **P0-07 — Starter Taxonomy v1 (`INV-18`):** Triển khai thực thể `Skill` (12 kỹ năng) và `ErrorPattern` (38 mã lỗi `UPPER_SNAKE_CASE` song ngữ `vi`/`en`, định danh SHA-256 tất định, cấm tuyệt đối `UNCLASSIFIED`) trong `Errify.ErrorAnalysis.Domain`.

### Verified (Kiểm chứng & Nghiệm thu)
- **Agent 4 Gatekeeper Audit:** Đạt **PASS / APPROVE** (0 P0, 0 P1; 71/71 unit/architecture/invariant tests pass; `dotnet build` 0 Warning/0 Error; `dotnet format --verify-no-changes` đạt chuẩn; xóa bỏ code template mẫu Blazor/HTTP).

## [Unreleased]

### Added (Đã thêm)
- **Quy trình AI Agents:** Thiết lập hệ thống 4 sub-agents điều phối bởi Command Center Orchestrator.
- **Tech Stack Setup:** Chốt sử dụng .NET 8 (Web API) cho Backend, Blazor WebAssembly/Auto cho Frontend, triển khai toàn bộ trên Docker.
- **Rules:** Bắt buộc ghi nhận Changelog và chạy Review bởi Agent 4 trước khi push code lên GitHub.
- **Phase 1 Scope:** Đưa tính năng Admin Portal (CRUD câu hỏi, Import JSON/MD) và Nút bấm tích hợp AI (FakeProvider) lên Phase 1 để hỗ trợ tạo dữ liệu sớm.

### Changed (Đã thay đổi)
- **User Constraints:** Gỡ bỏ giới hạn độ tuổi (16+) và khóa cứng trình độ. Thay vào đó, áp dụng mặc định cơ chế ẩn danh Zero-PII cho mọi user mới đăng ký để đảm bảo an toàn dữ liệu.
- **AI Routing:** Cập nhật chiến lược chọn Model (Sonnet/GPT cho UI/Boilerplate; Opus/Neon/Carbon cho logic phức tạp) để tối ưu chi phí token.

### Security (Bảo mật)
- **INV-01 (Invariants):** Xác nhận lại quy tắc DTO trả về cho Frontend tuyệt đối không được chứa thông tin đáp án đúng (CorrectAnswer/IsCorrect).
