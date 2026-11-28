using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Domain.Entities;
using Errify.UserProfile.Domain.Enums;

namespace Errify.UserProfile.Application.Commands.Feedbacks;

public sealed record SubmitUserFeedbackCommand(
    Guid UserId,
    string UserDisplayName,
    string UserEmail,
    FeedbackCategory Category,
    string Title,
    string Content) : IRequest<Result<UserFeedbackDto>>;

public sealed class SubmitUserFeedbackCommandHandler
    : IRequestHandler<SubmitUserFeedbackCommand, Result<UserFeedbackDto>>
{
    private readonly IUserFeedbackRepository _repository;
    private readonly IUserProfileUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public SubmitUserFeedbackCommandHandler(
        IUserFeedbackRepository repository,
        IUserProfileUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<UserFeedbackDto>> HandleAsync(
        SubmitUserFeedbackCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Content))
        {
            return Result.Failure<UserFeedbackDto>(UserProfileErrors.InvalidFeedbackInput);
        }

        UserFeedback feedback = UserFeedback.Create(
            Guid.NewGuid(),
            request.UserId,
            request.UserDisplayName,
            request.UserEmail,
            request.Category,
            request.Title,
            request.Content,
            _timeProvider.GetUtcNow());

        await _repository.AddAsync(feedback, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(feedback.ToDto());
    }
}

public sealed record ListMyFeedbacksQuery(
    Guid UserId,
    int Skip = 0,
    int Take = 50) : IRequest<Result<IReadOnlyList<UserFeedbackDto>>>;

public sealed class ListMyFeedbacksQueryHandler
    : IRequestHandler<ListMyFeedbacksQuery, Result<IReadOnlyList<UserFeedbackDto>>>
{
    private readonly IUserFeedbackRepository _repository;

    public ListMyFeedbacksQueryHandler(IUserFeedbackRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<IReadOnlyList<UserFeedbackDto>>> HandleAsync(
        ListMyFeedbacksQuery request,
        CancellationToken cancellationToken = default)
    {
        int skip = Math.Max(0, request.Skip);
        int take = Math.Clamp(request.Take, 1, 100);

        IReadOnlyList<UserFeedback> items = await _repository
            .ListByUserAsync(request.UserId, skip, take, cancellationToken)
            .ConfigureAwait(false);

        List<UserFeedbackDto> dtos = items.Select(static f => f.ToDto()).ToList();
        return Result.Success<IReadOnlyList<UserFeedbackDto>>(dtos);
    }
}

public sealed record SearchAdminFeedbacksQuery(
    string? Search = null,
    FeedbackCategory? Category = null,
    FeedbackStatus? Status = null,
    string? SortBy = null,
    string? SortDir = null,
    int Skip = 0,
    int Take = 20) : IRequest<Result<AdminFeedbacksPageDto>>;

public sealed class SearchAdminFeedbacksQueryHandler
    : IRequestHandler<SearchAdminFeedbacksQuery, Result<AdminFeedbacksPageDto>>
{
    private readonly IUserFeedbackRepository _repository;

    public SearchAdminFeedbacksQueryHandler(IUserFeedbackRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<AdminFeedbacksPageDto>> HandleAsync(
        SearchAdminFeedbacksQuery request,
        CancellationToken cancellationToken = default)
    {
        int skip = Math.Max(0, request.Skip);
        int take = Math.Clamp(request.Take, 1, 100);

        AdminFeedbacksPageDto page = await _repository
            .SearchPagedAsync(
                request.Search,
                request.Category,
                request.Status,
                request.SortBy,
                request.SortDir,
                skip,
                take,
                cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(page);
    }
}

public sealed record ResolveUserFeedbackCommand(
    Guid FeedbackId,
    FeedbackStatus Status,
    string? AdminReply,
    Guid AdminUserId) : IRequest<Result<UserFeedbackDto>>;

public sealed class ResolveUserFeedbackCommandHandler
    : IRequestHandler<ResolveUserFeedbackCommand, Result<UserFeedbackDto>>
{
    private readonly IUserFeedbackRepository _repository;
    private readonly IUserProfileUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ResolveUserFeedbackCommandHandler(
        IUserFeedbackRepository repository,
        IUserProfileUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<UserFeedbackDto>> HandleAsync(
        ResolveUserFeedbackCommand request,
        CancellationToken cancellationToken = default)
    {
        UserFeedback? feedback = await _repository
            .GetByIdAsync(request.FeedbackId, cancellationToken)
            .ConfigureAwait(false);

        if (feedback is null)
        {
            return Result.Failure<UserFeedbackDto>(UserProfileErrors.FeedbackNotFound);
        }

        feedback.UpdateResolution(
            request.Status,
            request.AdminReply,
            request.AdminUserId,
            _timeProvider.GetUtcNow());

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(feedback.ToDto());
    }
}

public sealed record DeleteUserFeedbackCommand(Guid FeedbackId) : IRequest<Result>;

public sealed class DeleteUserFeedbackCommandHandler
    : IRequestHandler<DeleteUserFeedbackCommand, Result>
{
    private readonly IUserFeedbackRepository _repository;
    private readonly IUserProfileUnitOfWork _unitOfWork;

    public DeleteUserFeedbackCommandHandler(
        IUserFeedbackRepository repository,
        IUserProfileUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> HandleAsync(
        DeleteUserFeedbackCommand request,
        CancellationToken cancellationToken = default)
    {
        UserFeedback? feedback = await _repository
            .GetByIdAsync(request.FeedbackId, cancellationToken)
            .ConfigureAwait(false);

        if (feedback is null)
        {
            return Result.Failure(UserProfileErrors.FeedbackNotFound);
        }

        _repository.Remove(feedback);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
