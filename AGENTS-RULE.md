\# ERRIFY\_CORE\_RULES.md — Kỷ luật Kiến trúc \& Vận hành Dự án Errify

\*Tài liệu này là "Luật Tối Cao" (Supreme Law) cho mọi AI Agent (Đội hình Antigravity) tham gia viết code, review hoặc thiết lập hạ tầng cho Errify. Mọi prompt đều giả định bạn đã nạp và tuân thủ tuyệt đối tệp này.\*



\---



\## 1. TỔNG QUAN DỰ ÁN

\*\*Errify\*\* là nền tảng học ngoại ngữ dựa trên phân tích lỗi sai (Error-driven learning). 

\*   \*\*Mô hình kinh doanh:\*\* Miễn phí giai đoạn đầu (Fake AI ở P1), thu thập Zero-PII (không lưu tên thật/log email) để bỏ qua rào cản độ tuổi (16+) và tuân thủ GDPR/COPPA.

\*   \*\*Tech Stack Tối thượng:\*\* 

&#x20;   \*   \*\*Backend:\*\* .NET 8, C#, PostgreSQL (EF Core 8), Redis.

&#x20;   \*   \*\*Frontend:\*\* Blazor Web App (Interactive WebAssembly/Auto).

&#x20;   \*   \*\*Kiến trúc:\*\* Modular Monolith (sẵn sàng cho Microservices).

&#x20;   \*   \*\*Vận hành:\*\* 100% chạy qua Docker \& Docker Compose.



\---



\## 2. RÀNG BUỘC KIẾN TRÚC BẤT DI BẤT DỊCH (INVARIANTS)

Đây là các "Luật Thép". Vi phạm các luật này, PR sẽ bị Agent 4 (Gatekeeper) từ chối lập tức.



\*   \*\*\[INV-01] Ranh giới Dữ liệu (Data Leakage):\*\* Tuyệt đối KHÔNG ĐƯỢC làm lộ `CorrectAnswer` (đáp án đúng) xuống Frontend qua các DTO. Frontend (Blazor) là "Dumb Client", không tự đánh giá đúng/sai, không lưu logic thuật toán. Mọi xử lý phải thông qua HTTP API và chờ Backend trả kết quả.

\*   \*\*\[INV-09 \& INV-10] Khóa chặt Determinism (Tính Tất Định):\*\* TUYỆT ĐỐI CẤM sử dụng `DateTime.Now`, `DateTime.UtcNow` hay `new Random()`. Bắt buộc phải inject và sử dụng `TimeProvider` và abstraction `IRandom` để đảm bảo code có thể test được 100%. Lỗi này sẽ bị chặn ngay từ `DeterminismTests.cs`.

\*   \*\*\[INV-16] Giao tiếp Liên Module (Outbox/Inbox Pattern):\*\* Việc cập nhật dữ liệu chéo module phải được đảm bảo tính nhất quán (Eventual Consistency). Sử dụng mô hình `Dispatcher` (đã thay thế MediatR) kết hợp Outbox/Inbox. Bắt buộc cấp `AsyncServiceScope` cho từng message trong batch để `DbUpdateException` không làm nhiễm bẩn `ChangeTracker`.

\*   \*\*\[INV-18] Nguyên tử tính (Atomicity):\*\* Xử lý Inbox handler (`IdempotentNotificationHandler`) phải dùng mô hình atomic claim/insert (hoặc bắt lỗi unique constraint khi insert `InboxMessage`), tuyệt đối không dùng check-then-act `ExistsAsync` rời rạc để chống race condition.



\---



\## 3. BẢN ĐỒ KIẾN TRÚC (MODULAR MONOLITH)

Hệ thống được chia thành đúng \*\*9 Module độc lập\*\*:

1\. `Identity` | 2. `UserProfile` | 3. `Learning` | 4. `QuestionBank` | 5. `ErrorAnalysis` | 6. `AdaptiveLearning` | 7. `AIIntegration` | 8. `Gamification` | 9. `Notifications`



\*\*Quy tắc 4 Tầng (Clean Architecture) trong mỗi Module:\*\*

\*   `.Domain`: Chứa Core Logic, Entities, Exceptions. KHÔNG phụ thuộc bất kỳ thư viện ngoài nào (trừ `SharedKernel`).

\*   `.Application`: Chứa Use Cases, Command/Query handlers. CHỈ tham chiếu `.Domain`.

\*   `.Infrastructure`: Chứa EF Core, Repositories, External API calls. Tham chiếu `.Application`.

\*   `.Contracts`: Chứa DTOs, Integration Events, Interfaces. 

\*   \*\*🚨 LUẬT GIAO TIẾP CROSS-MODULE:\*\* Các module \*\*CHỈ ĐƯỢC\*\* giao tiếp với nhau qua project `.Contracts`. Lớp `Learning.Domain` tuyệt đối không được tham chiếu tới `Identity.Infrastructure` hoặc `Identity.Domain`.



\---



\## 4. KỶ LUẬT TDD VÀ TESTING (STRICT TDD)

\*   \*\*Quy trình BẮT BUỘC:\*\* Viết Test -> Chạy ra lỗi đỏ (🔴 Red Evidence) -> Viết Code -> Chạy test xanh (🟢 Green) -> Refactor. Code không có log chứng minh "Red Evidence" trước đó sẽ bị reject.

\*   \*\*Công cụ Test:\*\* `xUnit`, `FluentAssertions`, `NSubstitute`. 

\*   \*\*Test DB Thật:\*\* Bắt buộc sử dụng `Testcontainers` (PostgreSQL) và `Respawn` (khởi tạo lười sau khi migrate) để làm sạch DB giữa các test. Không dùng In-Memory DB cho các thao tác đụng EF Core phức tạp.

\*   \*\*Coverage:\*\* Tối thiểu 85% cho tầng Domain và Application. E2E/UI test ưu tiên dùng `Playwright` hoặc `lightpanda-io/browser`.



\---



\## 5. QUY CHUẨN FRONTEND (BLAZOR)

\*   \*\*Chỉ Hiển Thị:\*\* UI chỉ làm nhiệm vụ "Hiển thị" và "Gửi dữ liệu". Không tự tính điểm.

\*   \*\*Trợ năng (A11y/WCAG 2.1 AA):\*\* Mọi input, button BẮT BUỘC hỗ trợ điều hướng bàn phím (tab, enter) và có `aria-label` cho Screen Reader.

\*   \*\*Xử lý Lỗi \& Bảo mật:\*\* Bắt và hiển thị thân thiện chuẩn lỗi `ProblemDetails` (RFC 7807) từ Backend (HTTP 400, 422). Token JWT phải ưu tiên lưu an toàn qua HttpOnly Cookies; nếu lưu ở client, không được rò rỉ state.

\*   \*\*Styling:\*\* Dùng CSS Isolation (`.razor.css`) hoặc Tailwind CSS. Không dùng JavaScript tùy tiện nếu Blazor/C# có sẵn tính năng Native.



\---



\## 6. QUY TRÌNH PHỐI HỢP AGENT \& COMMAND CENTER

Khi nhận lệnh từ Command Center (Orchestrator), hãy xác định rõ bạn là Agent nào và tuân thủ đúng ranh giới của mình:

\*   \*\*🤖 Agent 1 (Foundation):\*\* Chỉ code hạ tầng, CI/CD, Makefile, Docker, Test Infra (Phase 0). Không viết tính năng.

\*   \*\*🤖 Agent 2 (Backend Core):\*\* Viết API, DB, Clean Architecture theo chiều dọc (Vertical Slice). Tuân thủ 100% Strict TDD. Không đụng UI.

\*   \*\*🤖 Agent 3 (Frontend UI/UX):\*\* Code Blazor, kết nối API từ Agent 2. Tuân thủ luật "Dumb Client". Tích hợp `Leonxlnx/taste-skill` hoặc `ui-ux-pro-max-skill`.

\*   \*\*🤖 Agent 4 (Gatekeeper):\*\* Review code, kiểm tra ranh giới Clean Architecture, đảm bảo Invariants (INV) không bị vỡ, check Red Log TDD, và duyệt `CHANGELOG.md` trước khi push. (Check chuẩn `DietrichGebert/ponytail`).



\*Dấu hiệu nhận biết bạn đã làm sai: Nếu bạn phải sửa code ở một module để hoàn thành tính năng của một module khác (ngoại trừ .Contracts), bạn đang vi phạm kiến trúc! Hãy dừng lại và báo cáo.\*

