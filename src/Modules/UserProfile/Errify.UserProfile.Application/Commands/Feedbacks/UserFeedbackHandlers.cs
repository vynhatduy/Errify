using Errify.Identity.Contracts;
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
    private const string DefaultFallbackDisplayName = "Thành viên Errify";

    private readonly IUserFeedbackRepository _repository;
    private readonly IUserProfileUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly IIdentityEmailGateway? _identityEmailGateway;

    public SubmitUserFeedbackCommandHandler(
        IUserFeedbackRepository repository,
        IUserProfileUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        IIdentityEmailGateway? identityEmailGateway = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _identityEmailGateway = identityEmailGateway;
    }

    public async Task<Result<UserFeedbackDto>> HandleAsync(
        SubmitUserFeedbackCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Content))
        {
            return Result.Failure<UserFeedbackDto>(UserProfileErrors.InvalidFeedbackInput);
        }

        (string resolvedDisplayName, string resolvedEmail) = await ResolveSenderIdentityAsync(
            request.UserId,
            request.UserDisplayName,
            request.UserEmail,
            _identityEmailGateway,
            cancellationToken).ConfigureAwait(false);

        UserFeedback feedback = UserFeedback.Create(
            Guid.NewGuid(),
            request.UserId,
            resolvedDisplayName,
            resolvedEmail,
            request.Category,
            request.Title,
            request.Content,
            _timeProvider.GetUtcNow());

        await _repository.AddAsync(feedback, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(feedback.ToDto());
    }

    internal static async Task<(string DisplayName, string Email)> ResolveSenderIdentityAsync(
        Guid userId,
        string? currentDisplayName,
        string? currentEmail,
        IIdentityEmailGateway? identityEmailGateway,
        CancellationToken cancellationToken)
    {
        string displayName = currentDisplayName?.Trim() ?? string.Empty;
        string email = currentEmail?.Trim() ?? string.Empty;

        bool needsDisplayName = string.IsNullOrWhiteSpace(displayName)
            || string.Equals(displayName, DefaultFallbackDisplayName, StringComparison.OrdinalIgnoreCase);
        bool needsEmail = string.IsNullOrWhiteSpace(email);

        if ((!needsDisplayName && !needsEmail) || identityEmailGateway is null)
        {
            return (string.IsNullOrWhiteSpace(displayName) ? DefaultFallbackDisplayName : displayName, email);
        }

        UserEmailContact? contact = await identityEmailGateway
            .GetUserEmailContactAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        if (contact is not null)
        {
            if (needsEmail && !string.IsNullOrWhiteSpace(contact.Email))
            {
                email = contact.Email.Trim();
            }

            if (needsDisplayName)
            {
                if (!string.IsNullOrWhiteSpace(contact.DisplayName))
                {
                    displayName = contact.DisplayName.Trim();
                }
                else if (!string.IsNullOrWhiteSpace(email))
                {
                    int atIndex = email.IndexOf('@');
                    displayName = atIndex > 0 ? email[..atIndex] : email;
                }
            }
        }

        if (string.IsNullOrWhiteSpace(displayName))
        {
            displayName = DefaultFallbackDisplayName;
        }

        return (displayName, email);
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
    private const string DefaultFallbackDisplayName = "Thành viên Errify";

    private readonly IUserFeedbackRepository _repository;
    private readonly IIdentityEmailGateway? _identityEmailGateway;

    public SearchAdminFeedbacksQueryHandler(
        IUserFeedbackRepository repository,
        IIdentityEmailGateway? identityEmailGateway = null)
    {
        _repository = repository;
        _identityEmailGateway = identityEmailGateway;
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

        if (page.Items.Count == 0 || _identityEmailGateway is null)
        {
            return Result.Success(page);
        }

        var cache = new Dictionary<Guid, (string DisplayName, string Email)>();
        var enrichedItems = new List<UserFeedbackDto>(page.Items.Count);

        foreach (UserFeedbackDto item in page.Items)
        {
            bool needsResolution = string.IsNullOrWhiteSpace(item.UserEmail)
                || string.IsNullOrWhiteSpace(item.UserDisplayName)
                || string.Equals(item.UserDisplayName.Trim(), DefaultFallbackDisplayName, StringComparison.OrdinalIgnoreCase);

            if (!needsResolution)
            {
                enrichedItems.Add(item);
                continue;
            }

            if (!cache.TryGetValue(item.UserId, out (string DisplayName, string Email) resolved))
            {
                resolved = await SubmitUserFeedbackCommandHandler.ResolveSenderIdentityAsync(
                    item.UserId,
                    item.UserDisplayName,
                    item.UserEmail,
                    _identityEmailGateway,
                    cancellationToken).ConfigureAwait(false);
                cache[item.UserId] = resolved;
            }

            enrichedItems.Add(item with
            {
                UserDisplayName = resolved.DisplayName,
                UserEmail = resolved.Email
            });
        }

        return Result.Success(page with { Items = enrichedItems });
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
