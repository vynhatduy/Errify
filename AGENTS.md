# Errify Workspace Rules

## 1. Thực thi trực tiếp & Kiểm chứng trước khi báo cáo
- **Tự thực thi lệnh trong workspace:** Khi được giao nhiệm vụ sinh cấu trúc dự án, mã nguồn, cấu hình hoặc script, agent phải tự chạy lệnh trực tiếp để tạo và cập nhật các tệp tương ứng trong workspace thay vì chỉ xuất code/script cho người dùng tự chạy.
- **Kiểm chứng bắt buộc:** Sau khi sinh hoặc chỉnh sửa mã nguồn, agent phải tự chạy build và test để kiểm chứng kết quả trước khi hoàn tất lượt làm việc. Nếu môi trường thiếu công cụ cần thiết (ví dụ chưa cài `dotnet` trên host), phải báo rõ nguyên nhân và đề xuất phương án thực thi thay thế (như chạy qua container Docker) thay vì bỏ qua bước kiểm chứng.

## 2. Quy chuẩn báo cáo kết quả
- **Chỉ trả báo cáo tiếng Việt, không kèm mã nguồn:** Sau khi hoàn tất thực thi và test, chỉ phản hồi bằng báo cáo ngắn gọn, súc tích bằng tiếng Việt (tóm tắt việc đã làm, danh sách tệp/hạng mục chính đã tạo hoặc cập nhật, và kết quả build/test thực tế).
- **Không in code block / mã nguồn** vào câu trả lời cuối cùng, trừ khi người dùng yêu cầu rõ ràng bằng văn bản.

## 3. Tham chiếu cấu hình đội ngũ Agent
- Các system prompt chi tiết của từng vai trò được lưu tại `.antigravity/`:
  - `system_prompt_command_center.md`
  - `system_prompt_agent_1_foundation.md`
  - `system_prompt_agent_2_backend_core.md`
  - `system_prompt_agent_3_blazor_frontend.md`
  - `system_prompt_agent_4_reviewer.md`
