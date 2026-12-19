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

public sealed class ForgotPasswordFormModel
{
    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ.")]
    public string Email { get; set; } = string.Empty;
}

public sealed class ResetPasswordFormModel
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [MinLength(8, ErrorMessage = "Mật khẩu phải có ít nhất 8 ký tự.")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu mới.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu xác nhận không khớp.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed record AuthUserResponse(
    Guid UserId,
    string Email,
    string Role = "Learner",
    bool IsEmailVerified = false,
    bool RequiresEmailVerification = false);

public sealed record VerificationPolicyViewModel(bool RequireEmailVerification);

public sealed record AdminAuthSettingsViewModel(
    bool RequireEmailVerification,
    string SmtpHost,
    int SmtpPort,
    bool SmtpUseSsl,
    string SmtpUsername,
    bool HasSmtpPassword,
    string? MaskedSmtpPassword,
    string SmtpFromEmail,
    string SmtpFromName,
    bool IsSmtpConfigured,
    DateTimeOffset? UpdatedAtUtc);

public sealed record UpdateAdminAuthSettingsRequest(
    bool RequireEmailVerification,
    string SmtpHost,
    int SmtpPort,
    bool SmtpUseSsl,
    string SmtpUsername,
    string? SmtpPassword,
    bool ClearSmtpPassword,
    string SmtpFromEmail,
    string SmtpFromName);

public sealed record UserSettingsViewModel(
    string UiLanguage,
    string ExplanationLanguage,
    int ToneMode,
    int DifficultyPreset,
    string TimeZone);

public sealed record UserPrivacySettingsViewModel(
    bool ProfilePublic,
    bool ShowFavoriteMistakes,
    bool ShowTitles,
    bool LeaderboardOptIn);

public sealed record UserProfileViewModel(
    Guid UserId,
    UserSettingsViewModel Settings,
    DateTimeOffset UpdatedAtUtc,
    UserPrivacySettingsViewModel? PrivacySettings = null);

public sealed record UpdateUserSettingsRequest(
    string UiLanguage,
    string ExplanationLanguage,
    int ToneMode,
    int DifficultyPreset,
    string TimeZone);

public sealed record UpdateUserPrivacyRequest(
    bool ProfilePublic,
    bool ShowFavoriteMistakes,
    bool ShowTitles,
    bool LeaderboardOptIn);

public sealed record UserDirectoryItemViewModel(
    Guid UserId,
    string DisplayName,
    string EmailPreview,
    string Role,
    DateTimeOffset CreatedAtUtc);

public sealed record PublicUserProfileViewModel(
    Guid UserId,
    string DisplayName,
    string EmailPreview,
    string Role,
    DateTimeOffset JoinedAtUtc,
    bool IsOwnProfile,
    bool IsPrivate,
    bool ShowFavoriteMistakes,
    bool ShowTitles,
    int TotalXp,
    int CurrentStreak,
    int HighestStreak,
    DateTimeOffset? LastActiveDateUtc,
    IReadOnlyList<UserErrorSummaryViewModel> TopErrors,
    string? Bio = null);

public sealed record UserAccountInfoViewModel(
    Guid UserId,
    string Email,
    string DisplayName,
    string? Bio,
    string? PhoneNumber,
    string Role,
    bool IsEmailVerified,
    DateTimeOffset CreatedAtUtc);

public sealed record UpdateAccountInfoRequest(
    string? DisplayName,
    string? Bio,
    string? PhoneNumber);

public sealed record ChangePasswordRequest(
    string CurrentPassword,
    string NewPassword);

public sealed record UserDataExportViewModel(
    string FileName,
    string JsonContent);

public sealed record UserCardItemViewModel(
    Guid CardId,
    string Code,
    string Title,
    string Description,
    int Category,
    int Rarity,
    string IconKey,
    bool IsOwned,
    int Quantity,
    DateTimeOffset? AwardedAtUtc,
    DateTimeOffset? LastAwardedAtUtc,
    long? RecipientNumber,
    long TotalIssuedCount,
    string UnlockHint,
    string? RelatedErrorPatternCode = null,
    string? KnowledgeSummary = null,
    string? ExampleIncorrect = null,
    string? ExampleCorrect = null,
    string? StudyTipVi = null,
    DateTimeOffset? NextReviewAtUtc = null,
    int ReviewIntervalDays = 0,
    int ReviewCount = 0,
    DateTimeOffset? LastReviewedAtUtc = null,
    bool IsDue = false,
    bool? LastRemembered = null);

public sealed record MyCardsCollectionViewModel(
    int OwnedCount,
    int TotalCount,
    IReadOnlyList<UserCardItemViewModel> Cards,
    int DueCount = 0);

public sealed record CardDetailViewModel(
    Guid CardId,
    string Code,
    string Title,
    string Description,
    int Category,
    int Rarity,
    string IconKey,
    bool IsOwned,
    int Quantity,
    DateTimeOffset? AwardedAtUtc,
    DateTimeOffset? LastAwardedAtUtc,
    long? RecipientNumber,
    long TotalIssuedCount,
    string UnlockHint,
    string? RelatedErrorPatternCode,
    string? KnowledgeSummary,
    string? ExampleIncorrect,
    string? ExampleCorrect,
    string? StudyTipVi,
    bool CanPracticeRelatedContent,
    DateTimeOffset? NextReviewAtUtc = null,
    int ReviewIntervalDays = 0,
    int ReviewCount = 0,
    DateTimeOffset? LastReviewedAtUtc = null,
    bool IsDue = false,
    bool? LastRemembered = null);

public sealed record UserSessionViewModel(
    Guid SessionId,
    string? LoginIpAddress,
    string? LastIpAddress,
    string? UserAgent,
    string Browser,
    string OperatingSystem,
    string DeviceType,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset LastSeenAtUtc,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? RevokedAtUtc,
    string? RevocationReason,
    string Status,
    bool IsCurrent);

public sealed record RevokeSessionsResponseViewModel(int RevokedCount);
