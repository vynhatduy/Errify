using Errify.AIIntegration.Domain;
using Errify.SharedKernel.Results;

namespace Errify.AIIntegration.Application.Abstractions;

public sealed record AiUsageDecision(bool IsAllowed, Error? Error, TimeSpan? RetryAfter)
{
    public static AiUsageDecision Allowed { get; } = new(true, null, null);
}

public sealed record AiUsageRecord(
    AiFeature Feature,
    string Model,
    long InputTokens,
    long OutputTokens,
    decimal Units);

/// <summary>Kiểm tra hạn mức theo người dùng và ngân sách tháng trước khi gọi AI.</summary>
public interface IAiUsageGuard
{
    Task<AiUsageDecision> CheckAsync(AiFeature feature, CancellationToken cancellationToken = default);
}

/// <summary>Ghi nhận một lượt gọi AI kèm chi phí ước tính.</summary>
public interface IAiUsageRecorder
{
    Task RecordAsync(AiUsageRecord record, CancellationToken cancellationToken = default);
}

/// <summary>Ngữ cảnh người gọi AI trong request hiện tại (do Host điền).</summary>
public interface IAiCallContext
{
    Guid? UserId { get; }

    bool IsAdmin { get; }

    void Set(Guid? userId, bool isAdmin);
}

/// <summary>Nơi nhà cung cấp AI báo cáo số token thực tế (nếu có) cho lượt gọi hiện tại.</summary>
public interface IAiUsageCapture
{
    bool HasValue { get; }

    long InputTokens { get; }

    long OutputTokens { get; }

    void Report(long inputTokens, long outputTokens);
}

/// <summary>Ném ra từ lớp đo đếm khi vượt hạn mức hoặc ngân sách; Host ánh xạ sang HTTP 429.</summary>
public sealed class AiUsageLimitExceededException : Exception
{
    public AiUsageLimitExceededException(Error error, TimeSpan? retryAfter)
        : base(error.Message)
    {
        Error = error;
        RetryAfter = retryAfter;
    }

    public Error Error { get; }

    public TimeSpan? RetryAfter { get; }
}
