# Changelog

Tất cả những thay đổi nổi bật của dự án này sẽ được ghi lại trong tệp này.
Dự án tuân thủ các nguyên tắc của Modular Monolith và TDD.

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