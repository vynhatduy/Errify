using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.AIIntegration.Domain.Entities;

/// <summary>Hạn mức riêng cho một người dùng, ghi đè hạn mức mặc định của chính sách.</summary>
public sealed class AiUserLimitOverride : Entity
{
    private AiUserLimitOverride()
    {
    }

    private AiUserLimitOverride(
        Guid id,
        Guid userId,
        AiFeature feature,
        int maxCalls,
        int windowMinutes,
        DateTimeOffset nowUtc)
        : base(id)
    {
        UserId = userId;
        Feature = feature;
        MaxCalls = maxCalls;
        WindowMinutes = windowMinutes;
        UpdatedAtUtc = nowUtc;
    }

    public Guid UserId { get; private set; }

    public AiFeature Feature { get; private set; }

    public int MaxCalls { get; private set; }

    public int WindowMinutes { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static AiUserLimitOverride Create(
        Guid id,
        Guid userId,
        AiFeature feature,
        int maxCalls,
        int windowMinutes,
        DateTimeOffset nowUtc)
    {
        Validate(userId, feature, maxCalls, windowMinutes);
        return new AiUserLimitOverride(id, userId, feature, maxCalls, windowMinutes, nowUtc);
    }

    public void Update(int maxCalls, int windowMinutes, DateTimeOffset nowUtc)
    {
        Validate(UserId, Feature, maxCalls, windowMinutes);
        MaxCalls = maxCalls;
        WindowMinutes = windowMinutes;
        UpdatedAtUtc = nowUtc;
    }

    private static void Validate(Guid userId, AiFeature feature, int maxCalls, int windowMinutes)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("AiUsage.InvalidUser", "Người dùng không hợp lệ.");
        }

        if (feature is not (AiFeature.Tutor or AiFeature.Tts or AiFeature.Stt))
        {
            throw new DomainException("AiUsage.InvalidFeature", "Tính năng AI không hỗ trợ đặt hạn mức theo người dùng.");
        }

        AiUsagePolicy.ValidateLimit(maxCalls, windowMinutes, feature.ToString());
    }
}
