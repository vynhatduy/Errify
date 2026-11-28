using Errify.SharedKernel.Results;

namespace Errify.UserProfile.Application;

public static class UserProfileErrors
{
    public static readonly Error NotFound = new(
        "UserProfile.NotFound",
        "User profile was not found.");

    public static readonly Error InvalidDonationBankName = new(
        "DonationSettings.InvalidBankName",
        "Tên ngân hàng không được để trống khi bật thông tin ủng hộ và tối đa 128 ký tự.");

    public static readonly Error InvalidDonationAccountNumber = new(
        "DonationSettings.InvalidAccountNumber",
        "Số tài khoản không được để trống khi bật thông tin ủng hộ và tối đa 64 ký tự.");

    public static readonly Error InvalidDonationQrImage = new(
        "DonationSettings.InvalidQrImage",
        "Mã QR phải là liên kết HTTP(S) hợp lệ hoặc ảnh PNG/JPEG/WEBP (tối đa 512 KB).");

    public static readonly Error DonationFieldTooLong = new(
        "DonationSettings.FieldTooLong",
        "Tên chủ tài khoản tối đa 128 ký tự và lời nhắn tối đa 500 ký tự.");

    public static readonly Error DonationRecordNotFound = new(
        "DonationRecord.NotFound",
        "Không tìm thấy bản ghi ủng hộ này.");

    public static readonly Error DuplicateDonorName = new(
        "DonationRecord.DuplicateDonorName",
        "Tên người ủng hộ này đã tồn tại trong danh sách.");

    public static readonly Error InvalidDonationInput = new(
        "DonationRecord.InvalidInput",
        "Vui lòng nhập tên người ủng hộ hợp lệ và số tiền lớn hơn 0.");

    public static readonly Error FeedbackNotFound = new(
        "UserFeedback.NotFound",
        "Không tìm thấy góp ý yêu cầu.");

    public static readonly Error InvalidFeedbackInput = new(
        "UserFeedback.InvalidInput",
        "Tiêu đề và nội dung góp ý không được để trống.");
}
