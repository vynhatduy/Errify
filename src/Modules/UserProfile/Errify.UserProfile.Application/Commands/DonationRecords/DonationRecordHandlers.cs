using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Domain.Entities;

namespace Errify.UserProfile.Application.Commands.DonationRecords;

public sealed record RecordDonationCommand(
    string DonorName,
    long AmountVnd,
    string? Note,
    Guid AdminUserId) : IRequest<Result<RecordDonationResultDto>>;

public sealed class RecordDonationCommandHandler
    : IRequestHandler<RecordDonationCommand, Result<RecordDonationResultDto>>
{
    private readonly IDonationRecordRepository _repository;
    private readonly IUserProfileUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public RecordDonationCommandHandler(
        IDonationRecordRepository repository,
        IUserProfileUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<RecordDonationResultDto>> HandleAsync(
        RecordDonationCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.DonorName) || request.AmountVnd <= 0)
        {
            return Result.Failure<RecordDonationResultDto>(UserProfileErrors.InvalidDonationInput);
        }

        string normalizedKey = DonationRecord.NormalizeDonorKey(request.DonorName);
        if (normalizedKey.Length == 0 || normalizedKey.Length > 150)
        {
            return Result.Failure<RecordDonationResultDto>(UserProfileErrors.InvalidDonationInput);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        DonationRecord? existing = await _repository
            .GetByNormalizedKeyAsync(normalizedKey, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            existing.AddContribution(request.AmountVnd, request.Note, request.AdminUserId, now);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success(new RecordDonationResultDto(existing.ToDto(), WasMerged: true, request.AmountVnd));
        }

        DonationRecord created = DonationRecord.Create(
            Guid.NewGuid(),
            request.DonorName,
            request.AmountVnd,
            request.Note,
            request.AdminUserId,
            now);

        await _repository.AddAsync(created, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(new RecordDonationResultDto(created.ToDto(), WasMerged: false, request.AmountVnd));
    }
}

public sealed record UpdateDonationRecordCommand(
    Guid RecordId,
    string DonorName,
    long TotalAmountVnd,
    int DonationCount,
    string? LastNote,
    Guid AdminUserId) : IRequest<Result<DonationRecordDto>>;

public sealed class UpdateDonationRecordCommandHandler
    : IRequestHandler<UpdateDonationRecordCommand, Result<DonationRecordDto>>
{
    private readonly IDonationRecordRepository _repository;
    private readonly IUserProfileUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public UpdateDonationRecordCommandHandler(
        IDonationRecordRepository repository,
        IUserProfileUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<DonationRecordDto>> HandleAsync(
        UpdateDonationRecordCommand request,
        CancellationToken cancellationToken = default)
    {
        DonationRecord? record = await _repository
            .GetByIdAsync(request.RecordId, cancellationToken)
            .ConfigureAwait(false);

        if (record is null)
        {
            return Result.Failure<DonationRecordDto>(UserProfileErrors.DonationRecordNotFound);
        }

        if (string.IsNullOrWhiteSpace(request.DonorName) || request.TotalAmountVnd <= 0 || request.DonationCount < 1)
        {
            return Result.Failure<DonationRecordDto>(UserProfileErrors.InvalidDonationInput);
        }

        string normalizedKey = DonationRecord.NormalizeDonorKey(request.DonorName);
        if (!string.Equals(normalizedKey, record.NormalizedDonorKey, StringComparison.Ordinal))
        {
            DonationRecord? conflict = await _repository
                .GetByNormalizedKeyAsync(normalizedKey, cancellationToken)
                .ConfigureAwait(false);

            if (conflict is not null && conflict.Id != record.Id)
            {
                return Result.Failure<DonationRecordDto>(UserProfileErrors.DuplicateDonorName);
            }
        }

        record.UpdateDetails(
            request.DonorName,
            request.TotalAmountVnd,
            request.DonationCount,
            request.LastNote,
            request.AdminUserId,
            _timeProvider.GetUtcNow());

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(record.ToDto());
    }
}

public sealed record DeleteDonationRecordCommand(Guid RecordId) : IRequest<Result>;

public sealed class DeleteDonationRecordCommandHandler
    : IRequestHandler<DeleteDonationRecordCommand, Result>
{
    private readonly IDonationRecordRepository _repository;
    private readonly IUserProfileUnitOfWork _unitOfWork;

    public DeleteDonationRecordCommandHandler(
        IDonationRecordRepository repository,
        IUserProfileUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> HandleAsync(
        DeleteDonationRecordCommand request,
        CancellationToken cancellationToken = default)
    {
        DonationRecord? record = await _repository
            .GetByIdAsync(request.RecordId, cancellationToken)
            .ConfigureAwait(false);

        if (record is null)
        {
            return Result.Failure(UserProfileErrors.DonationRecordNotFound);
        }

        _repository.Remove(record);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

public sealed record GetDonationLeaderboardQuery(int Top = 50) : IRequest<Result<DonationLeaderboardDto>>;

public sealed class GetDonationLeaderboardQueryHandler
    : IRequestHandler<GetDonationLeaderboardQuery, Result<DonationLeaderboardDto>>
{
    private readonly IDonationRecordRepository _repository;

    public GetDonationLeaderboardQueryHandler(IDonationRecordRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<DonationLeaderboardDto>> HandleAsync(
        GetDonationLeaderboardQuery request,
        CancellationToken cancellationToken = default)
    {
        int top = Math.Clamp(request.Top, 1, 100);
        DonationLeaderboardDto leaderboard = await _repository
            .GetLeaderboardAsync(top, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(leaderboard);
    }
}

public sealed record SearchAdminDonationRecordsQuery(
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null,
    int Skip = 0,
    int Take = 20) : IRequest<Result<AdminDonationRecordsPageDto>>;

public sealed class SearchAdminDonationRecordsQueryHandler
    : IRequestHandler<SearchAdminDonationRecordsQuery, Result<AdminDonationRecordsPageDto>>
{
    private readonly IDonationRecordRepository _repository;

    public SearchAdminDonationRecordsQueryHandler(IDonationRecordRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<AdminDonationRecordsPageDto>> HandleAsync(
        SearchAdminDonationRecordsQuery request,
        CancellationToken cancellationToken = default)
    {
        int skip = Math.Max(0, request.Skip);
        int take = Math.Clamp(request.Take, 1, 100);

        AdminDonationRecordsPageDto page = await _repository
            .SearchPagedAsync(request.Search, request.SortBy, request.SortDir, skip, take, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(page);
    }
}
