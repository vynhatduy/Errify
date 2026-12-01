using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Domain;
using Errify.AIIntegration.Domain.Entities;
using Errify.SharedKernel.Results;

namespace Errify.AIIntegration.Application.Usage;

public static class AiUsageErrors
{
    public static readonly Error BudgetExceeded = new(
        "AiUsage.BudgetExceeded",
        "Hệ thống đã đạt ngân sách AI của tháng này nên tạm thời không thể gọi AI. Vui lòng thử lại sau.");

    public static readonly Error InvalidFeature = new(
        "AiUsage.InvalidFeature",
        "Tính năng AI không hợp lệ. Chỉ chấp nhận Tutor, Tts hoặc Stt.");

    public static readonly Error UserNotFound = new(
        "AiUsage.UserNotFound",
        "Không tìm thấy người dùng với email đã nhập.");

    public static readonly Error OverrideNotFound = new(
        "AiUsage.OverrideNotFound",
        "Không tìm thấy hạn mức riêng của người dùng này.");

    public static Error RateLimited(AiFeature feature, int maxCalls, int windowMinutes, TimeSpan retryAfter)
    {
        string name = feature switch
        {
            AiFeature.Tutor => "Gia sư AI",
            AiFeature.Tts => "đọc văn bản (TTS)",
            AiFeature.Stt => "nhận diện giọng nói (STT)",
            _ => "AI"
        };

        int waitMinutes = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalMinutes));
        return new Error(
            "AiUsage.RateLimited",
            $"Bạn đã dùng hết {maxCalls} lượt {name} trong {FormatWindow(windowMinutes)}. Vui lòng thử lại sau khoảng {waitMinutes} phút.");
    }

    private static string FormatWindow(int minutes)
    {
        if (minutes % 1440 == 0)
        {
            return $"{minutes / 1440} ngày";
        }

        return minutes % 60 == 0 ? $"{minutes / 60} giờ" : $"{minutes} phút";
    }

    public static bool TryParseUserFeature(string? raw, out AiFeature feature)
    {
        feature = default;
        return Enum.TryParse(raw?.Trim(), ignoreCase: true, out feature)
               && feature is AiFeature.Tutor or AiFeature.Tts or AiFeature.Stt;
    }
}

public static class AiUsageMonth
{
    public static DateTimeOffset StartOf(DateTimeOffset nowUtc)
    {
        DateTimeOffset utc = nowUtc.ToUniversalTime();
        return new DateTimeOffset(utc.Year, utc.Month, 1, 0, 0, 0, TimeSpan.Zero);
    }

    public static DateTimeOffset StartOfDay(DateTimeOffset nowUtc)
    {
        DateTimeOffset utc = nowUtc.ToUniversalTime();
        return new DateTimeOffset(utc.Year, utc.Month, utc.Day, 0, 0, 0, TimeSpan.Zero);
    }
}

public sealed class AiUsageGuard : IAiUsageGuard
{
    private readonly IAiUsageStore _store;
    private readonly IAiCallContext _context;
    private readonly IAiRuntimeSettingsProvider _settingsProvider;
    private readonly TimeProvider _timeProvider;

    public AiUsageGuard(
        IAiUsageStore store,
        IAiCallContext context,
        IAiRuntimeSettingsProvider settingsProvider,
        TimeProvider timeProvider)
    {
        _store = store;
        _context = context;
        _settingsProvider = settingsProvider;
        _timeProvider = timeProvider;
    }

    public async Task<AiUsageDecision> CheckAsync(AiFeature feature, CancellationToken cancellationToken = default)
    {
        AiUsagePolicy? policy = await _store.GetPolicyAsync(cancellationToken).ConfigureAwait(false);
        if (policy is null)
        {
            return AiUsageDecision.Allowed;
        }

        if (_context.IsAdmin && policy.AdminsExempt)
        {
            return AiUsageDecision.Allowed;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();

        if (policy.MonthlyBudgetUsd > 0m
            && policy.BudgetEnforcement == AiBudgetEnforcement.Block
            && _settingsProvider.GetCurrentSnapshot().UseRealAi)
        {
            decimal spent = await _store
                .SumCostAsync(AiUsageMonth.StartOf(now), cancellationToken)
                .ConfigureAwait(false);

            if (spent >= policy.MonthlyBudgetUsd)
            {
                return new AiUsageDecision(false, AiUsageErrors.BudgetExceeded, null);
            }
        }

        if (_context.UserId is not Guid userId || feature == AiFeature.QuestionGeneration)
        {
            return AiUsageDecision.Allowed;
        }

        (int maxCalls, int windowMinutes) = policy.GetLimit(feature);
        AiUserLimitOverride? overrideLimit = await _store
            .GetOverrideAsync(userId, feature, cancellationToken)
            .ConfigureAwait(false);
        if (overrideLimit is not null)
        {
            maxCalls = overrideLimit.MaxCalls;
            windowMinutes = overrideLimit.WindowMinutes;
        }

        if (maxCalls <= 0)
        {
            return AiUsageDecision.Allowed;
        }

        TimeSpan window = TimeSpan.FromMinutes(windowMinutes);
        AiCallWindowCount used = await _store
            .CountCallsAsync(userId, feature, now - window, cancellationToken)
            .ConfigureAwait(false);

        if (used.Count < maxCalls)
        {
            return AiUsageDecision.Allowed;
        }

        TimeSpan retryAfter = used.OldestUtc is DateTimeOffset oldest
            ? oldest + window - now
            : window;
        if (retryAfter < TimeSpan.FromSeconds(1))
        {
            retryAfter = TimeSpan.FromSeconds(1);
        }

        return new AiUsageDecision(
            false,
            AiUsageErrors.RateLimited(feature, maxCalls, windowMinutes, retryAfter),
            retryAfter);
    }
}

public sealed class AiUsageRecorder : IAiUsageRecorder
{
    private readonly IAiUsageStore _store;
    private readonly IAiCallContext _context;
    private readonly IAiRuntimeSettingsProvider _settingsProvider;
    private readonly TimeProvider _timeProvider;

    public AiUsageRecorder(
        IAiUsageStore store,
        IAiCallContext context,
        IAiRuntimeSettingsProvider settingsProvider,
        TimeProvider timeProvider)
    {
        _store = store;
        _context = context;
        _settingsProvider = settingsProvider;
        _timeProvider = timeProvider;
    }

    public async Task RecordAsync(AiUsageRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        bool isReal = _settingsProvider.GetCurrentSnapshot().UseRealAi;
        AiUsagePolicy policy = await _store.GetPolicyAsync(cancellationToken).ConfigureAwait(false)
                               ?? AiUsagePolicy.CreateDefault(now);

        decimal cost = isReal
            ? policy.CalculateCostUsd(record.Feature, record.InputTokens, record.OutputTokens, record.Units)
            : 0m;

        var log = new AiUsageLog(
            Guid.NewGuid(),
            _context.UserId,
            record.Feature,
            record.Model,
            record.InputTokens,
            record.OutputTokens,
            record.Units,
            cost,
            isReal,
            now);

        await _store.AddLogAsync(log, cancellationToken).ConfigureAwait(false);
    }
}
