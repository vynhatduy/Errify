using Errify.SharedKernel.Results;

namespace Errify.AIIntegration.Application;

public static class AiIntegrationErrors
{
    public static readonly Error InvalidBaseUrl = new(
        "AiIntegration.InvalidBaseUrl",
        "Base URL phải là đường dẫn http:// hoặc https:// hợp lệ.");

    public static readonly Error InvalidField = new(
        "AiIntegration.InvalidField",
        "Thông tin cấu hình AI không hợp lệ.");

    public static readonly Error ApiKeyRequired = new(
        "AiIntegration.ApiKeyRequired",
        "Vui lòng nhập API Key (hoặc giữ key đã lưu) trước khi bật chế độ AI thật.");

    public static readonly Error PromptRequired = new(
        "AiIntegration.PromptRequired",
        "Vui lòng nhập nội dung prompt để thử nghiệm model.");

    public static readonly Error PersistenceUnavailable = new(
        "AiIntegration.PersistenceUnavailable",
        "Không thể lưu cấu hình AI vì dịch vụ cơ sở dữ liệu chưa được kích hoạt.");
}
