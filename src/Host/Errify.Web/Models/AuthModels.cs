using System.ComponentModel.DataAnnotations;

namespace Errify.Web.Models;

public sealed class LoginFormModel
{
    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    public string Password { get; set; } = string.Empty;
}

public sealed class RegisterFormModel
{
    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [MinLength(8, ErrorMessage = "Mật khẩu phải có ít nhất 8 ký tự.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu.")]
    [Compare(nameof(Password), ErrorMessage = "Mật khẩu xác nhận không khớp.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed record AuthUserResponse(Guid UserId, string Email, string Role = "Learner");

public sealed record UserSettingsViewModel(
    string UiLanguage,
    string ExplanationLanguage,
    int ToneMode,
    int DifficultyPreset,
    string TimeZone);

public sealed record UserProfileViewModel(
    Guid UserId,
    UserSettingsViewModel Settings,
    DateTimeOffset UpdatedAtUtc);
