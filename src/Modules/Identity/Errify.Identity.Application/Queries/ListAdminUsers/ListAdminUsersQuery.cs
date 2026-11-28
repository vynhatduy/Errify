using Errify.Identity.Application.Abstractions;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Queries.ListAdminUsers;

public sealed record ListAdminUsersQuery(
    string? Search = null,
    int Skip = 0,
    int Take = 50,
    string? Role = null,
    bool? IsEmailVerified = null,
    bool? IsLockedOut = null,
    string? SortBy = null,
    string? SortDir = null) : IRequest<Result<AdminUsersPageDto>>;

public sealed record AdminUserDto(
    Guid Id,
    string Email,
    string Role,
    bool IsEmailVerified,
    int FailedLoginAttempts,
    bool IsLockedOut,
    DateTimeOffset? LockoutEndUtc,
    DateTimeOffset CreatedAtUtc)
{
    public static AdminUserDto FromEntity(User user, DateTimeOffset nowUtc) => new(
        user.Id,
        user.Email,
        user.Role,
        user.IsEmailVerified,
        user.FailedLoginAttempts,
        user.IsLockedOut(nowUtc),
        user.LockoutEndUtc,
        user.CreatedAtUtc);
}

public sealed record AdminUsersPageDto(
    IReadOnlyList<AdminUserDto> Users,
    int TotalCount,
    int AdminCount,
    int VerifiedCount,
    int LockedOutCount,
    int FilteredCount = 0);

public sealed class ListAdminUsersQueryHandler
    : IRequestHandler<ListAdminUsersQuery, Result<AdminUsersPageDto>>
{
    private readonly IIdentityRepository _repository;
    private readonly TimeProvider _timeProvider;

    public ListAdminUsersQueryHandler(
        IIdentityRepository repository,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AdminUsersPageDto>> HandleAsync(
        ListAdminUsersQuery request,
        CancellationToken cancellationToken = default)
    {
        int skip = Math.Max(0, request.Skip);
        int take = Math.Clamp(request.Take, 1, 100);
        DateTimeOffset now = _timeProvider.GetUtcNow();

        bool hasExtendedCriteria =
            !string.IsNullOrWhiteSpace(request.Role)
            || request.IsEmailVerified.HasValue
            || request.IsLockedOut.HasValue
            || !string.IsNullOrWhiteSpace(request.SortBy)
            || !string.IsNullOrWhiteSpace(request.SortDir);

        IReadOnlyList<User> users;
        int totalCount;
        int filteredCount;
        int adminCount;
        int verifiedCount;
        int lockedOutCount;

        if (hasExtendedCriteria)
        {
            (users, totalCount, filteredCount, adminCount, verifiedCount, lockedOutCount) =
                await _repository
                    .SearchUsersForAdminAsync(
                        request.Search,
                        request.Role,
                        request.IsEmailVerified,
                        request.IsLockedOut,
                        request.SortBy,
                        request.SortDir,
                        now,
                        skip,
                        take,
                        cancellationToken)
                    .ConfigureAwait(false);
        }
        else
        {
            (users, totalCount, adminCount, verifiedCount, lockedOutCount) =
                await _repository
                    .ListUsersForAdminAsync(request.Search, now, skip, take, cancellationToken)
                    .ConfigureAwait(false);
            filteredCount = string.IsNullOrWhiteSpace(request.Search) ? totalCount : users.Count;
        }

        List<AdminUserDto> dtos = users
            .Select(user => AdminUserDto.FromEntity(user, now))
            .ToList();

        return Result.Success(new AdminUsersPageDto(
            dtos,
            totalCount,
            adminCount,
            verifiedCount,
            lockedOutCount,
            filteredCount));
    }
}
