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

### Phase 2.5 — Signal-Cluster Reflex Trainer (Môi trường Huấn luyện Phản xạ theo Dấu hiệu)
**Mục tiêu:** Rèn phản xạ biến đổi động từ/cấu trúc tự động theo cụm dấu hiệu nhận biết (`SignalTag`) với cơ chế gõ phím liên tục và sửa lỗi tức thì tại chỗ.
**Phạm vi:**
- **Gom cụm theo dấu hiệu (`QuestionBank`):** Bổ sung `SignalTag` (ví dụ `yesterday`, `every day`, `at the moment`, `since 2020`), bộ dữ liệu mẫu phản xạ theo cụm và truy vấn nhóm cụm qua `IQuestionBankGateway` (ưu tiên `ErrorPatternCode` yếu từ `IErrorAnalysisGateway`).
- **Phiên phản xạ & Chấm tức thì (`Learning` & `Errify.Api`):** `ReflexSession` gồm nhiều cụm dấu hiệu nối tiếp (3–5 câu/cụm). API tuân thủ `INV-01` (không trả đáp án trước), chấm tức thì từng câu; nếu sai ở lần thử đầu tiên vẫn phát `QuestionFailedIntegrationEvent` qua Outbox (`INV-16`), chặn chuyển câu cho tới khi người dùng sửa lại đúng.
- **Blazor UI (`/reflex`):** Tối ưu điều khiển bàn phím (`Enter` gửi liên tục, tự động focus), hiển thị đáp án/giải thích ngay bên cạnh dòng sai, giữ nguyên focus tại chỗ đến khi đúng.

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