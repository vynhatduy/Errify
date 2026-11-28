using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.SampleSeed;
using Errify.QuestionBank.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Queries.GetSampleSeedStatus;

public sealed record GetSampleSeedStatusQuery : IRequest<Result<SampleSeedStatusDto>>;

public sealed class GetSampleSeedStatusQueryHandler
    : IRequestHandler<GetSampleSeedStatusQuery, Result<SampleSeedStatusDto>>
{
    private readonly ISampleSeedImportRepository _seedImportRepository;
    private readonly ISampleQuestionSeedProvider _seedProvider;

    public GetSampleSeedStatusQueryHandler(
        ISampleSeedImportRepository seedImportRepository,
        ISampleQuestionSeedProvider seedProvider)
    {
        _seedImportRepository = seedImportRepository;
        _seedProvider = seedProvider;
    }

    public async Task<Result<SampleSeedStatusDto>> HandleAsync(
        GetSampleSeedStatusQuery request,
        CancellationToken cancellationToken = default)
    {
        SampleSeedImport? record = await _seedImportRepository
            .GetBySeedKeyAsync(SampleQuestionSeedCatalog.SeedKey, cancellationToken)
            .ConfigureAwait(false);

        int availableCount = _seedProvider.GetQuestions().Count;

        if (record is null)
        {
            return Result.Success(new SampleSeedStatusDto(
                IsImported: false,
                ImportedAtUtc: null,
                ImportedByEmail: null,
                QuestionCount: 0,
                AvailableCount: availableCount));
        }

        return Result.Success(new SampleSeedStatusDto(
            IsImported: true,
            ImportedAtUtc: record.ImportedAtUtc,
            ImportedByEmail: record.ImportedByEmail,
            QuestionCount: record.QuestionCount,
            AvailableCount: availableCount));
    }
}
