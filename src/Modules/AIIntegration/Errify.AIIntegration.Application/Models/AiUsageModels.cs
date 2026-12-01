using Errify.AIIntegration.Domain.Entities;

namespace Errify.AIIntegration.Application.Models;

public sealed record AiUsagePolicyDto(
    decimal ChatInputPricePerMillionUsd,
    decimal ChatOutputPricePerMillionUsd,
    decimal TtsPricePerMillionCharsUsd,
    decimal SttPricePerMinuteUsd,
    decimal MonthlyBudgetUsd,
    string BudgetEnforcement,
    bool AdminsExempt,
    int TutorMaxCalls,
    int TutorWindowMinutes,
    int TtsMaxCalls,
    int TtsWindowMinutes,
    int SttMaxCalls,
    int SttWindowMinutes,
    DateTimeOffset? UpdatedAtUtc)
{
    public static AiUsagePolicyDto FromEntity(AiUsagePolicy policy, bool persisted) => new(
        policy.ChatInputPricePerMillionUsd,
        policy.ChatOutputPricePerMillionUsd,
        policy.TtsPricePerMillionCharsUsd,
        policy.SttPricePerMinuteUsd,
        policy.MonthlyBudgetUsd,
        policy.BudgetEnforcement.ToString(),
        policy.AdminsExempt,
        policy.TutorMaxCalls,
        policy.TutorWindowMinutes,
        policy.TtsMaxCalls,
        policy.TtsWindowMinutes,
        policy.SttMaxCalls,
        policy.SttWindowMinutes,
        persisted ? policy.UpdatedAtUtc : null);
}

public sealed record AiFeatureUsageDto(
    string Feature,
    long Calls,
    long InputTokens,
    long OutputTokens,
    decimal CostUsd);

public sealed record AiUserUsageDto(
    Guid? UserId,
    string? Email,
    long Calls,
    decimal CostUsd);

public sealed record AiUsageAggregate(
    IReadOnlyList<AiFeatureUsageDto> ByFeature,
    IReadOnlyList<AiUserUsageDto> TopUsers);

public sealed record AiUsageSummaryDto(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    long TotalCalls,
    decimal TotalCostUsd,
    decimal TodayCostUsd,
    decimal MonthCostUsd,
    decimal MonthlyBudgetUsd,
    string BudgetEnforcement,
    IReadOnlyList<AiFeatureUsageDto> ByFeature,
    IReadOnlyList<AiUserUsageDto> TopUsers);

public sealed record AiUserLimitOverrideDto(
    Guid UserId,
    string? Email,
    string Feature,
    int MaxCalls,
    int WindowMinutes,
    DateTimeOffset UpdatedAtUtc)
{
    public static AiUserLimitOverrideDto FromEntity(AiUserLimitOverride entity) => new(
        entity.UserId,
        null,
        entity.Feature.ToString(),
        entity.MaxCalls,
        entity.WindowMinutes,
        entity.UpdatedAtUtc);
}
