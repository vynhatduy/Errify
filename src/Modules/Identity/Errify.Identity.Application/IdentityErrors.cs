using Errify.SharedKernel.Results;

namespace Errify.Identity.Application;

public static class IdentityErrors
{
    public static readonly Error EmailAlreadyExists = new(
        "Identity.EmailAlreadyExists",
        "An account with this email already exists.");

    public static readonly Error InvalidPassword = new(
        "Identity.InvalidPassword",
        "Password must be at least 8 characters long.");

    public static readonly Error InvalidCredentials = new(
        "Identity.InvalidCredentials",
        "Invalid email or password.");

    public static readonly Error AccountLockedOut = new(
        "Identity.AccountLockedOut",
        "Account is temporarily locked due to repeated failed login attempts.");

    public static readonly Error InvalidVerificationToken = new(
        "Identity.InvalidVerificationToken",
        "Email verification token is invalid or expired.");

    public static readonly Error InvalidRefreshToken = new(
        "Identity.InvalidRefreshToken",
        "Refresh token is invalid or expired.");

    public static readonly Error RefreshTokenReused = new(
        "Identity.RefreshTokenReused",
        "Refresh token reuse detected. All tokens in this session family have been revoked.");

    public static readonly Error ConcurrencyConflict = new(
        "Identity.ConcurrencyConflict",
        "The operation conflicted with a concurrent update. Please retry.");

    public static readonly Error UserNotFound = new(
        "Identity.UserNotFound",
        "Authenticated user could not be found.");

    public static readonly Error InvalidRole = new(
        "Identity.InvalidRole",
        "Role must be either 'Learner' or 'Admin'.");

    public static readonly Error CannotDemoteSelf = new(
        "Identity.CannotDemoteSelf",
        "You cannot remove your own Admin role.");

    public static readonly Error CannotDemoteLastAdmin = new(
        "Identity.CannotDemoteLastAdmin",
        "Cannot demote the last remaining Admin account.");

    public static readonly Error CannotLockSelf = new(
        "Identity.CannotLockSelf",
        "You cannot lock your own account.");

    public static readonly Error CannotLockLastAdmin = new(
        "Identity.CannotLockLastAdmin",
        "Cannot lock the last remaining Admin account.");

    public static readonly Error CannotDeleteSelf = new(
        "Identity.CannotDeleteSelf",
        "You cannot delete your own account.");

    public static readonly Error CannotDeleteLastAdmin = new(
        "Identity.CannotDeleteLastAdmin",
        "Cannot delete the last remaining Admin account.");

    public static readonly Error InvalidLockDuration = new(
        "Identity.InvalidLockDuration",
        "Lock duration must be between 5 minutes and 365 days.");

    public static readonly Error CurrentPasswordIncorrect = new(
        "Identity.CurrentPasswordIncorrect",
        "Mật khẩu hiện tại không chính xác.");

    public static readonly Error NewPasswordSameAsCurrent = new(
        "Identity.NewPasswordSameAsCurrent",
        "Mật khẩu mới phải khác mật khẩu hiện tại.");

    public static readonly Error InvalidPersonalInfo = new(
        "Identity.InvalidPersonalInfo",
        "Thông tin cá nhân không hợp lệ.");

    public static readonly Error EmailNotVerified = new(
        "Identity.EmailNotVerified",
        "Tài khoản của bạn đang chờ xác thực email bằng mã OTP. Vui lòng hoàn tất xác thực để tiếp tục.");

    public static readonly Error EmailAlreadyVerified = new(
        "Identity.EmailAlreadyVerified",
        "Email của tài khoản này đã được xác thực.");

    public static readonly Error OtpCooldownActive = new(
        "Identity.OtpCooldownActive",
        "Vui lòng đợi ít nhất 60 giây trước khi yêu cầu gửi lại mã OTP.");

    public static readonly Error SmtpNotConfigured = new(
        "Identity.SmtpNotConfigured",
        "Chưa cấu hình máy chủ SMTP (Host và Email người gửi) để gửi email OTP.");

    public static readonly Error EmailSendFailed = new(
        "Identity.EmailSendFailed",
        "Không thể gửi email qua SMTP. Vui lòng kiểm tra lại cấu hình máy chủ thư.");

    public static readonly Error InvalidPasswordResetToken = new(
        "Identity.InvalidPasswordResetToken",
        "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn (hiệu lực 5 phút).");

    public static readonly Error PasswordResetCooldownActive = new(
        "Identity.PasswordResetCooldownActive",
        "Vui lòng đợi ít nhất 60 giây trước khi yêu cầu gửi lại liên kết đặt lại mật khẩu.");

    public static readonly Error SessionNotFound = new(
        "Identity.SessionNotFound",
        "Không tìm thấy phiên đăng nhập.");

    public static readonly Error CannotRevokeCurrentSession = new(
        "Identity.CannotRevokeCurrentSession",
        "Không thể thu hồi phiên hiện tại bằng thao tác này. Vui lòng dùng nút Đăng xuất.");

    public static readonly Error CurrentSessionRequired = new(
        "Identity.CurrentSessionRequired",
        "Không xác định được phiên đăng nhập hiện tại. Vui lòng đăng nhập lại.");
}
