using Errify.Identity.Application.Abstractions;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Queries.SearchUsersDirectory;

public sealed record SearchUsersDirectoryQuery(
    string Query,
    int Take = 8,
    Guid? ViewerUserId = null,
    bool ViewerIsAdmin = false) : IRequest<Result<IReadOnlyList<UserDirectoryItemDto>>>;

public sealed record UserDirectoryItemDto(
    Guid UserId,
    string DisplayName,
    string EmailPreview,
    string Role,
    DateTimeOffset CreatedAtUtc);

public static class UserDirectoryFormatter
{
    public static string ResolveDisplayName(string? displayName, string email)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            return displayName.Trim();
        }

        return ExtractDisplayName(email);
    }

    public static string ExtractDisplayName(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return "Học viên";
        }

        int atIndex = email.IndexOf('@');
        return atIndex > 0 ? email[..atIndex] : email;
    }

    public static string FormatEmailPreview(string email, bool revealFullEmail)
    {
        if (revealFullEmail || string.IsNullOrWhiteSpace(email))
        {
            return email;
        }

        int atIndex = email.IndexOf('@');
        if (atIndex <= 0 || atIndex == email.Length - 1)
        {
            return "***";
        }

        string local = email[..atIndex];
        string domain = email[(atIndex + 1)..];
        string visiblePrefix = local.Length <= 2 ? local[..1] : local[..2];
        return $"{visiblePrefix}***@{domain}";
    }
}

public sealed class SearchUsersDirectoryQueryHandler
    : IRequestHandler<SearchUsersDirectoryQuery, Result<IReadOnlyList<UserDirectoryItemDto>>>
{
    private readonly IIdentityRepository _repository;

    public SearchUsersDirectoryQueryHandler(IIdentityRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<IReadOnlyList<UserDirectoryItemDto>>> HandleAsync(
        SearchUsersDirectoryQuery request,
        CancellationToken cancellationToken = default)
    {
        string trimmed = (request.Query ?? string.Empty).Trim();
        if (trimmed.Length < 1)
        {
            return Result.Success<IReadOnlyList<UserDirectoryItemDto>>([]);
        }

        int take = Math.Clamp(request.Take, 1, 20);
        IReadOnlyList<User> users = await _repository
            .SearchUsersDirectoryAsync(trimmed, take, cancellationToken)
            .ConfigureAwait(false);

        List<UserDirectoryItemDto> items = users
            .Select(user =>
            {
                bool isSelfOrAdmin = request.ViewerIsAdmin || (request.ViewerUserId.HasValue && request.ViewerUserId.Value == user.Id);
                return new UserDirectoryItemDto(
                    user.Id,
                    UserDirectoryFormatter.ResolveDisplayName(user.DisplayName, user.Email),
                    isSelfOrAdmin ? user.Email : string.Empty,
                    isSelfOrAdmin ? user.Role : string.Empty,
                    user.CreatedAtUtc);
            })
            .ToList();

        return Result.Success<IReadOnlyList<UserDirectoryItemDto>>(items);
    }
}
