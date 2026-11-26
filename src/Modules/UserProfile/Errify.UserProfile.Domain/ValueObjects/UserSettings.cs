using Errify.SharedKernel.Exceptions;
using Errify.UserProfile.Domain.Enums;

namespace Errify.UserProfile.Domain.ValueObjects;

public sealed record UserSettings
{
    public static readonly UserSettings Default = new(
        "vi",
        "vi",
        ToneMode.Gentle,
        DifficultyPreset.Easy,
        "Asia/Ho_Chi_Minh");

    private UserSettings()
    {
    }

    public UserSettings(
        string uiLanguage,
        string explanationLanguage,
        ToneMode toneMode,
        DifficultyPreset difficultyPreset,
        string timeZone)
    {
        if (string.IsNullOrWhiteSpace(uiLanguage))
        {
            throw new DomainException("UserProfile.InvalidUiLanguage", "UI language cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(explanationLanguage))
        {
            throw new DomainException("UserProfile.InvalidExplanationLanguage", "Explanation language cannot be empty.");
        }

        if (!Enum.IsDefined(toneMode))
        {
            throw new DomainException("UserProfile.InvalidToneMode", "Tone mode is invalid.");
        }

        if (!Enum.IsDefined(difficultyPreset))
        {
            throw new DomainException("UserProfile.InvalidDifficultyPreset", "Difficulty preset is invalid.");
        }

        string normalizedTimeZone = (timeZone ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedTimeZone) ||
            !TimeZoneInfo.TryFindSystemTimeZoneById(normalizedTimeZone, out _))
        {
            throw new DomainException("UserProfile.InvalidTimeZone", $"TimeZone '{timeZone}' is invalid.");
        }

        UiLanguage = uiLanguage.Trim().ToLowerInvariant();
        ExplanationLanguage = explanationLanguage.Trim().ToLowerInvariant();
        ToneMode = toneMode;
        DifficultyPreset = difficultyPreset;
        TimeZone = normalizedTimeZone;
    }

    public string UiLanguage { get; private set; } = string.Empty;

    public string ExplanationLanguage { get; private set; } = string.Empty;

    public ToneMode ToneMode { get; private set; }

    public DifficultyPreset DifficultyPreset { get; private set; }

    public string TimeZone { get; private set; } = string.Empty;
}
