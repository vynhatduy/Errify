using Errify.SharedKernel.Domain;

namespace Errify.AIIntegration.Domain.Entities;

/// <summary>Một lượt gọi AI đã được ghi nhận kèm chi phí ước tính.</summary>
public sealed class AiUsageLog : Entity
{
    private AiUsageLog()
    {
    }

    public AiUsageLog(
        Guid id,
        Guid? userId,
        AiFeature feature,
        string model,
        long inputTokens,
        long outputTokens,
        decimal units,
        decimal costUsd,
        bool isRealAi,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        UserId = userId;
        Feature = feature;
        Model = string.IsNullOrWhiteSpace(model) ? "unknown" : model.Trim();
        if (Model.Length > 128)
        {
            Model = Model[..128];
        }

        InputTokens = Math.Max(0, inputTokens);
        OutputTokens = Math.Max(0, outputTokens);
        Units = Math.Max(0m, units);
        CostUsd = Math.Max(0m, costUsd);
        IsRealAi = isRealAi;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid? UserId { get; private set; }

    public AiFeature Feature { get; private set; }

    public string Model { get; private set; } = "unknown";

    public long InputTokens { get; private set; }

    public long OutputTokens { get; private set; }

    /// <summary>Số ký tự (TTS) hoặc số phút (STT) đã dùng.</summary>
    public decimal Units { get; private set; }

    public decimal CostUsd { get; private set; }

    public bool IsRealAi { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }
}
