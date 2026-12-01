using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Application.Usage;
using Errify.AIIntegration.Domain;
using Errify.AIIntegration.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.AIIntegration.Application.Commands.AiUsageAdmin;

public sealed record GetAiUsagePolicyQuery : IRequest<Result<AiUsagePolicyDto>>;

public sealed class GetAiUsagePolicyQueryHandler : IRequestHandler<GetAiUsagePolicyQuery, Result<AiUsagePolicyDto>>
{
    private readonly IAiUsageStore _store;
    private readonly TimeProvider _timeProvider;

    public GetAiUsagePolicyQueryHandler(IAiUsageStore store, TimeProvider timeProvider)
    {
        _store = store;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AiUsagePolicyDto>> HandleAsync(
        GetAiUsagePolicyQuery request,
        CancellationToken cancellationToken = default)
    {
        AiUsagePolicy? policy = await _store.GetPolicyAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(policy is null
            ? AiUsagePolicyDto.FromEntity(AiUsagePolicy.CreateDefault(_timeProvider.GetUtcNow()), persisted: false)
            : AiUsagePolicyDto.FromEntity(policy, persisted: true));
    }
}

public sealed record UpdateAiUsagePolicyCommand(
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
    Guid? UpdatedByUserId) : IRequest<Result<AiUsagePolicyDto>>;

public sealed class UpdateAiUsagePolicyCommandHandler
    : IRequestHandler<UpdateAiUsagePolicyCommand, Result<AiUsagePolicyDto>>
{
    private readonly IAiUsageStore _store;
    private readonly TimeProvider _timeProvider;

    public UpdateAiUsagePolicyCommandHandler(IAiUsageStore store, TimeProvider timeProvider)
    {
        _store = store;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AiUsagePolicyDto>> HandleAsync(
        UpdateAiUsagePolicyCommand request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse(request.BudgetEnforcement?.Trim(), ignoreCase: true, out AiBudgetEnforcement enforcement)
            || !Enum.IsDefined(enforcement))
        {
            return Result.Failure<AiUsagePolicyDto>(new Error(
                "AiUsage.InvalidEnforcement",
                "Chế độ xử lý khi vượt ngân sách không hợp lệ (Block hoặc WarnOnly)."));
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        AiUsagePolicy policy = await _store.GetPolicyAsync(cancellationToken).ConfigureAwait(false)
                               ?? AiUsagePolicy.CreateDefault(now);

        try
        {
            policy.Update(
                request.ChatInputPricePerMillionUsd,
                request.ChatOutputPricePerMillionUsd,
                request.TtsPricePerMillionCharsUsd,
                request.SttPricePerMinuteUsd,
                request.MonthlyBudgetUsd,
                enforcement,
                request.AdminsExempt,
                request.TutorMaxCalls,
                request.TutorWindowMinutes,
                request.TtsMaxCalls,
                request.TtsWindowMinutes,
                request.SttMaxCalls,
                request.SttWindowMinutes,
                now,
                request.UpdatedByUserId);
        }
        catch (DomainException ex)
        {
            return Result.Failure<AiUsagePolicyDto>(ex.Error);
        }

        await _store.UpsertPolicyAsync(policy, cancellationToken).ConfigureAwait(false);
        return Result.Success(AiUsagePolicyDto.FromEntity(policy, persisted: true));
    }
}

public sealed record GetAiUsageSummaryQuery(
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    int TopUsers = 10) : IRequest<Result<AiUsageSummaryDto>>;

public sealed class GetAiUsageSummaryQueryHandler : IRequestHandler<GetAiUsageSummaryQuery, Result<AiUsageSummaryDto>>
{
    private readonly IAiUsageStore _store;
    private readonly TimeProvider _timeProvider;

    public GetAiUsageSummaryQueryHandler(IAiUsageStore store, TimeProvider timeProvider)
    {
        _store = store;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AiUsageSummaryDto>> HandleAsync(
        GetAiUsageSummaryQuery request,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        DateTimeOffset to = request.ToUtc ?? now;
        DateTimeOffset from = request.FromUtc ?? AiUsageMonth.StartOf(now);
        if (from > to)
        {
            (from, to) = (to, from);
        }

        int top = Math.Clamp(request.TopUsers, 1, 50);

        AiUsageAggregate aggregate = await _store
            .GetAggregateAsync(from, to, top, cancellationToken)
            .ConfigureAwait(false);
        decimal monthCost = await _store
            .SumCostAsync(AiUsageMonth.StartOf(now), cancellationToken)
            .ConfigureAwait(false);
        decimal todayCost = await _store
            .SumCostAsync(AiUsageMonth.StartOfDay(now), cancellationToken)
            .ConfigureAwait(false);
        AiUsagePolicy? policy = await _store.GetPolicyAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(new AiUsageSummaryDto(
            from,
            to,
            aggregate.ByFeature.Sum(static x => x.Calls),
            aggregate.ByFeature.Sum(static x => x.CostUsd),
            todayCost,
            monthCost,
            policy?.MonthlyBudgetUsd ?? 0m,
            (policy?.BudgetEnforcement ?? AiBudgetEnforcement.Block).ToString(),
            aggregate.ByFeature,
            aggregate.TopUsers));
    }
}

public sealed record ListAiUserLimitOverridesQuery : IRequest<Result<IReadOnlyList<AiUserLimitOverrideDto>>>;

public sealed class ListAiUserLimitOverridesQueryHandler
    : IRequestHandler<ListAiUserLimitOverridesQuery, Result<IReadOnlyList<AiUserLimitOverrideDto>>>
{
    private readonly IAiUsageStore _store;

    public ListAiUserLimitOverridesQueryHandler(IAiUsageStore store)
    {
        _store = store;
    }

    public async Task<Result<IReadOnlyList<AiUserLimitOverrideDto>>> HandleAsync(
        ListAiUserLimitOverridesQuery request,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<AiUserLimitOverride> items = await _store
            .ListOverridesAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<AiUserLimitOverrideDto> dtos = items.Select(AiUserLimitOverrideDto.FromEntity).ToList();
        return Result.Success(dtos);
    }
}

public sealed record SetAiUserLimitOverrideCommand(
    Guid UserId,
    string Feature,
    int MaxCalls,
    int WindowMinutes) : IRequest<Result<AiUserLimitOverrideDto>>;

public sealed class SetAiUserLimitOverrideCommandHandler
    : IRequestHandler<SetAiUserLimitOverrideCommand, Result<AiUserLimitOverrideDto>>
{
    private readonly IAiUsageStore _store;
    private readonly TimeProvider _timeProvider;

    public SetAiUserLimitOverrideCommandHandler(IAiUsageStore store, TimeProvider timeProvider)
    {
        _store = store;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AiUserLimitOverrideDto>> HandleAsync(
        SetAiUserLimitOverrideCommand request,
        CancellationToken cancellationToken = default)
    {
        if (!AiUsageErrors.TryParseUserFeature(request.Feature, out AiFeature feature))
        {
            return Result.Failure<AiUserLimitOverrideDto>(AiUsageErrors.InvalidFeature);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();

        try
        {
            AiUserLimitOverride? existing = await _store
                .GetOverrideAsync(request.UserId, feature, cancellationToken)
                .ConfigureAwait(false);

            AiUserLimitOverride entity;
            if (existing is null)
            {
                entity = AiUserLimitOverride.Create(
                    Guid.NewGuid(), request.UserId, feature, request.MaxCalls, request.WindowMinutes, now);
            }
            else
            {
                existing.Update(request.MaxCalls, request.WindowMinutes, now);
                entity = existing;
            }

            await _store.UpsertOverrideAsync(entity, cancellationToken).ConfigureAwait(false);
            return Result.Success(AiUserLimitOverrideDto.FromEntity(entity));
        }
        catch (DomainException ex)
        {
            return Result.Failure<AiUserLimitOverrideDto>(ex.Error);
        }
    }
}

public sealed record RemoveAiUserLimitOverrideCommand(Guid UserId, string Feature) : IRequest<Result>;

public sealed class RemoveAiUserLimitOverrideCommandHandler : IRequestHandler<RemoveAiUserLimitOverrideCommand, Result>
{
    private readonly IAiUsageStore _store;

    public RemoveAiUserLimitOverrideCommandHandler(IAiUsageStore store)
    {
        _store = store;
    }

    public async Task<Result> HandleAsync(
        RemoveAiUserLimitOverrideCommand request,
        CancellationToken cancellationToken = default)
    {
        if (!AiUsageErrors.TryParseUserFeature(request.Feature, out AiFeature feature))
        {
            return Result.Failure(AiUsageErrors.InvalidFeature);
        }

        bool removed = await _store
            .RemoveOverrideAsync(request.UserId, feature, cancellationToken)
            .ConfigureAwait(false);

        return removed ? Result.Success() : Result.Failure(AiUsageErrors.OverrideNotFound);
    }
}
