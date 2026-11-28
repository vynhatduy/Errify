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
}
