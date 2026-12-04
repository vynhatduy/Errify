# 04 — Danh sách Task (Cho Command Center)

**Quy trình sử dụng:** Command Center dùng file này để xuất Lệnh giao việc cho các Agent.

## PHASE 0 — Foundation

### P0-01 & P0-03 — Scaffold Architecture & Test Infra
- **Agent:** 1 (Foundation & DevOps)
- **Yêu cầu:** Viết BASH SCRIPT DUY NHẤT để tạo Solution `Errify.sln`, 9 module x 4 layers (Domain, App, Infra, Contracts). Cài đặt `Testcontainers`, `xUnit`, `Respawn`. Tạo `.editorconfig`.

### P0-04 — Docker Compose & Makefile
- **Agent:** 1 (Foundation & DevOps)
- **Yêu cầu:** Viết script tạo `docker-compose.yml` (Postgres, Redis, API, Blazor) và `Makefile` (`up`, `down`, `test`).

### P0-05 — SharedKernel: Result, DomainEvent, ProblemDetails
- **Agent:** 2 (Backend Core)
- **RED Tests:** `Result_Failure_CarriesStableErrorCode`, `DomainException_MapsTo422ProblemDetails`
- **Yêu cầu:** Xây dựng base classes cho Error Handling chuẩn RFC 7807.

### P0-06 — Outbox/Inbox Skeleton
- **Agent:** 2 (Backend Core)
- **RED Tests:** `SaveChanges_WritesOutboxMessageInSameTransaction`, `Inbox_SameMessageTwice_RunsOnce`

---

## PHASE 1 — Core Engine & Content Admin

### P1-01 — Auth & Zero-PII Profile (BE)
- **Agent:** 2 (Backend Core)
- **RED Tests:** `Register_CreatesUser_WithoutRequiringAge`, `Login_ReturnsHttpOnlyCookie`

### P1-02 — Content Model & Invariants (BE)
- **Agent:** 2 (Backend Core)
- **RED Tests:** `Question_WithMoreThan2Blanks_IsRejected`, `BlankCountOver1_NotAllowedForEasyInputs`

### P1-03 — AI Gateway & Fake Provider (BE)
- **Agent:** 2 (Backend Core)
- **RED Tests:** `AiProvider_IsLoadedFromSystemConfig`, `FakeProvider_ReturnsMockedData`
- **Yêu cầu:** Thiết lập bảng SystemConfig cho phép switch giữa Fake AI và AI thật.

### P1-04 — Admin Portal API (Import & Generate) (BE)
- **Agent:** 2 (Backend Core)
- **RED Tests:** `DownloadTemplate_ReturnsJsonAndMd`, `Import_ValidFile_UpsertsIdempotently`

### P1-05 — Learning Session & Next Item (BE)
- **Agent:** 2 (Backend Core)
- **RED Tests:** `NextItem_ResponseJson_ContainsNoAnswerFields` **[INV-01]**, `CreateSession_NoSameQuestionRepeated`

### P1-06 — Submit Attempt & Error Evaluator (BE)
- **Agent:** 2 (Backend Core)
- **RED Tests:** `Submit_SameIdempotencyKey_ReturnsSameResult`, `OneCharTypo_SpellingOnly_MatchesRule`

### P1-07 — Admin & Practice Blazor UI (FE)
- **Agent:** 3 (Blazor Frontend)
- **Yêu cầu:** Sử dụng `ui-ux-pro-max-skill`. Dựng màn hình Admin import JSON. Dựng màn hình Practice (MC, Guided, FreeText) gọi API. Không chứa business logic tại Client.

### P1-08 — GitHub Review & E2E Golden Path
- **Agent:** 4 (Reviewer) & 1 (DevOps)
- **Yêu cầu:** Chạy luồng: Admin sinh câu hỏi qua Fake AI -> User đăng ký -> Học -> Xem log lỗi. Agent 4 review toàn bộ code, cập nhật Changelog trước khi báo cáo User để push Git.

---

## PHASE 2.5 — Signal-Cluster Reflex Trainer (Reflex Signal Drilling)

### P2.5-01 — QuestionBank: SignalTag, Seed Cụm Dấu hiệu & Gateway (BE)
- **Agent:** 2 (Backend Core)
- **RED Tests:** `Question_SetSignalTag_NormalizesAndValidatesLength`, `GetReflexClusteredQuestions_GroupsBySignalTagAndPrioritizesWeakPatterns`, `EvaluateReflexAttempt_MatchesNormalizedTextAndHidesNothingFromGateway`
- **Yêu cầu:** Thêm `SignalTag` vào `Question` + migration `AddQuestionSignalTag`, seed bộ câu mẫu `<yesterday>`, `<every day>`, `<at the moment>`, `<since 2020>`, mở rộng `IQuestionBankGateway`.

### P2.5-02 — Learning: ReflexSession, Outbox First-Attempt Failure & API (BE)
- **Agent:** 2 (Backend Core)
- **RED Tests:** `StartReflexSession_ResponseContainsNoCorrectAnswer` **[INV-01]**, `SubmitReflexAttempt_WrongFirstTry_EmitsOutboxFailureAndBlocksNext` **[INV-16]**, `SubmitReflexAttempt_WrongThenRight_UnlocksNextWithoutDuplicateFailure`
- **Yêu cầu:** Tạo `ReflexSession` + `ReflexSessionItem`, migration `AddReflexSessions`, endpoints `/api/v1/learning/reflex-sessions*`, dùng `TimeProvider` & `IRandom` (`INV-10`).

### P2.5-03 — Blazor UI: ReflexTrainer (`/reflex`) & bUnit Tests (FE)
- **Agent:** 3 (Blazor Frontend)
- **RED Tests:** `ReflexTrainer_DisplaysSignalClustersAndAutoFocusesActiveInput`, `ReflexTrainer_OnWrongEnter_ShowsInlineCorrectionAndKeepsFocus`, `ReflexTrainer_OnCorrectEnter_UnlocksAndAdvancesFocus`
- **Yêu cầu:** Dumb Client (`INV-01`), hỗ trợ `Enter` liên tục, A11y (`aria-label`, `aria-live="polite"`), gắn link trên `NavMenu.razor`.

### P2.5-04 — Single-Card Reflex Flow & Admin Reflex CRUD/Import (BE + FE)
- **Agent:** 2 (Backend Core) & 3 (Blazor Frontend)
- **RED Tests (BE):** `ReflexQuestion_ValidatesFieldsAndTenseGroup`, `GetReflexClusteredQuestions_ReturnsBlockedPastPresentThenMixed16`, `AdminReflexEndpoints_CrudAndBulkImport_ValidateAndPersist`, `SubmitReflexAttempt_WrongFirstTry_AppendsDeduplicatedReviewItemAndComputesSummary`
- **RED Tests (FE/bUnit):** `ReflexTrainer_RendersOnlySingleActiveCard_WithProgressAndBaseVerb`, `ReflexTrainer_OnWrongThenRight_UnlocksNextAndShowsSummary`, `AdminReflexSection_CrudTemplateDownloadAndJsonImport_Work`
- **Yêu cầu:** Nâng cấp `/reflex` thành Single-Card Sequential Flow (4 Blocked Past + 4 Blocked Present + 8 Mixed + ôn lại câu sai cuối phiên + tổng kết Mixed score & median response time); bổ sung `ReflexQuestion` entity, migration, seed, `/api/v1/admin/reflex-questions*` (`AdminOnly`) và tab **Luyện phản xạ** trong `/admin`.