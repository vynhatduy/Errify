using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.AIIntegration.Domain.Entities;

/// <summary>
/// Chính sách chi phí và hạn mức gọi AI do Admin thiết lập (một dòng duy nhất).
/// MaxCalls = 0 nghĩa là không giới hạn; MonthlyBudgetUsd = 0 nghĩa là không đặt ngân sách.
/// </summary>
public sealed class AiUsagePolicy : AggregateRoot
{
    public static readonly Guid DefaultId = new("00000000-0000-0000-0000-00000000a102");

    public const int MaxWindowMinutes = 60 * 24 * 30;
    public const int MaxCallsUpperBound = 1_000_000;
    public const decimal MaxPriceUsd = 100_000m;

    private AiUsagePolicy()
    {
    }

    private AiUsagePolicy(Guid id)
        : base(id)
    {
    }

    public decimal ChatInputPricePerMillionUsd { get; private set; }

    public decimal ChatOutputPricePerMillionUsd { get; private set; }

    public decimal TtsPricePerMillionCharsUsd { get; private set; }

    public decimal SttPricePerMinuteUsd { get; private set; }

    public decimal MonthlyBudgetUsd { get; private set; }

    public AiBudgetEnforcement BudgetEnforcement { get; private set; } = AiBudgetEnforcement.Block;

    public bool AdminsExempt { get; private set; } = true;

    public int TutorMaxCalls { get; private set; }

    public int TutorWindowMinutes { get; private set; } = 60;

    public int TtsMaxCalls { get; private set; }

    public int TtsWindowMinutes { get; private set; } = 60;

    public int SttMaxCalls { get; private set; }

    public int SttWindowMinutes { get; private set; } = 60;

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public Guid? UpdatedByUserId { get; private set; }

    public static AiUsagePolicy CreateDefault(DateTimeOffset nowUtc)
    {
        return new AiUsagePolicy(DefaultId)
        {
            ChatInputPricePerMillionUsd = 0.15m,
            ChatOutputPricePerMillionUsd = 0.60m,
            TtsPricePerMillionCharsUsd = 15m,
            SttPricePerMinuteUsd = 0.006m,
            MonthlyBudgetUsd = 0m,
            BudgetEnforcement = AiBudgetEnforcement.Block,
            AdminsExempt = true,
            UpdatedAtUtc = nowUtc
        };
    }

    public void Update(
        decimal chatInputPricePerMillionUsd,
        decimal chatOutputPricePerMillionUsd,
        decimal ttsPricePerMillionCharsUsd,
        decimal sttPricePerMinuteUsd,
        decimal monthlyBudgetUsd,
        AiBudgetEnforcement budgetEnforcement,
        bool adminsExempt,
        int tutorMaxCalls,
        int tutorWindowMinutes,
        int ttsMaxCalls,
        int ttsWindowMinutes,
        int sttMaxCalls,
        int sttWindowMinutes,
        DateTimeOffset nowUtc,
        Guid? updatedByUserId)
    {
        ValidatePrice(chatInputPricePerMillionUsd, "ChatInputPrice");
        ValidatePrice(chatOutputPricePerMillionUsd, "ChatOutputPrice");
        ValidatePrice(ttsPricePerMillionCharsUsd, "TtsPrice");
        ValidatePrice(sttPricePerMinuteUsd, "SttPrice");
        ValidatePrice(monthlyBudgetUsd, "MonthlyBudget");

        if (!Enum.IsDefined(budgetEnforcement))
        {
            throw new DomainException("AiUsage.InvalidEnforcement", "Chế độ xử lý khi vượt ngân sách không hợp lệ.");
        }

        ValidateLimit(tutorMaxCalls, tutorWindowMinutes, "Tutor");
        ValidateLimit(ttsMaxCalls, ttsWindowMinutes, "TTS");
        ValidateLimit(sttMaxCalls, sttWindowMinutes, "STT");

        ChatInputPricePerMillionUsd = chatInputPricePerMillionUsd;
        ChatOutputPricePerMillionUsd = chatOutputPricePerMillionUsd;
        TtsPricePerMillionCharsUsd = ttsPricePerMillionCharsUsd;
        SttPricePerMinuteUsd = sttPricePerMinuteUsd;
        MonthlyBudgetUsd = monthlyBudgetUsd;
        BudgetEnforcement = budgetEnforcement;
        AdminsExempt = adminsExempt;
        TutorMaxCalls = tutorMaxCalls;
        TutorWindowMinutes = tutorWindowMinutes;
        TtsMaxCalls = ttsMaxCalls;
        TtsWindowMinutes = ttsWindowMinutes;
        SttMaxCalls = sttMaxCalls;
        SttWindowMinutes = sttWindowMinutes;
        UpdatedAtUtc = nowUtc;
        UpdatedByUserId = updatedByUserId;
    }

    public (int MaxCalls, int WindowMinutes) GetLimit(AiFeature feature)
    {
        return feature switch
        {
            AiFeature.Tutor => (TutorMaxCalls, TutorWindowMinutes),
            AiFeature.Tts => (TtsMaxCalls, TtsWindowMinutes),
            AiFeature.Stt => (SttMaxCalls, SttWindowMinutes),
            _ => (0, 0)
        };
    }

    /// <summary>Ước tính chi phí USD cho một lượt gọi dựa trên đơn giá hiện hành.</summary>
    public decimal CalculateCostUsd(AiFeature feature, long inputTokens, long outputTokens, decimal units)
    {
        decimal cost = feature switch
        {
            AiFeature.Tutor or AiFeature.QuestionGeneration =>
                (inputTokens * ChatInputPricePerMillionUsd / 1_000_000m)
                + (outputTokens * ChatOutputPricePerMillionUsd / 1_000_000m),
            AiFeature.Tts => units * TtsPricePerMillionCharsUsd / 1_000_000m,
            AiFeature.Stt => units * SttPricePerMinuteUsd,
            _ => 0m
        };

        return Math.Round(cost, 8, MidpointRounding.AwayFromZero);
    }

    public static void ValidateLimit(int maxCalls, int windowMinutes, string featureName)
    {
        if (maxCalls < 0 || maxCalls > MaxCallsUpperBound)
        {
            throw new DomainException(
                "AiUsage.InvalidMaxCalls",
                $"Số lượt gọi tối đa của {featureName} phải nằm trong khoảng 0 đến {MaxCallsUpperBound} (0 = không giới hạn).");
        }

        if (maxCalls > 0 && (windowMinutes < 1 || windowMinutes > MaxWindowMinutes))
        {
            throw new DomainException(
                "AiUsage.InvalidWindow",
                $"Khoảng thời gian của {featureName} phải nằm trong khoảng 1 đến {MaxWindowMinutes} phút.");
        }
    }

    private static void ValidatePrice(decimal value, string field)
    {
        if (value < 0m || value > MaxPriceUsd)
        {
            throw new DomainException(
                "AiUsage.InvalidPrice",
                $"{field} phải nằm trong khoảng 0 đến {MaxPriceUsd} USD.");
        }
    }
}
