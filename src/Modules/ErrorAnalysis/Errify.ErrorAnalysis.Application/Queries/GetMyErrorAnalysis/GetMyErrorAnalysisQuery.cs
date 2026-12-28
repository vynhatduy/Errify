using Errify.ErrorAnalysis.Application.Abstractions;
using Errify.ErrorAnalysis.Application.Models;
using Errify.ErrorAnalysis.Domain.Entities;
using Errify.ErrorAnalysis.Domain.Seed;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.ErrorAnalysis.Application.Queries.GetMyErrorAnalysis;

public sealed record GetMyErrorAnalysisQuery(Guid UserId)
    : IRequest<Result<IReadOnlyList<UserErrorSummaryDto>>>;

public sealed class GetMyErrorAnalysisQueryHandler
    : IRequestHandler<GetMyErrorAnalysisQuery, Result<IReadOnlyList<UserErrorSummaryDto>>>
{
    private static readonly IReadOnlyDictionary<string, ErrorPattern> TaxonomyByCode =
        StarterTaxonomyV1.ErrorPatterns.ToDictionary(static p => p.Code, StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, (string NameVi, string NameEn)> FallbackDisplayNames =
        new Dictionary<string, (string, string)>(StringComparer.Ordinal)
        {
            ["TENSE_FORM_ERROR"] = ("Dùng sai dạng động từ theo thì", "Incorrect Verb Tense Form")
        };

    private readonly IUserErrorRecordRepository _repository;

    public GetMyErrorAnalysisQueryHandler(IUserErrorRecordRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<IReadOnlyList<UserErrorSummaryDto>>> HandleAsync(
        GetMyErrorAnalysisQuery request,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<UserErrorRecord> records = await _repository
            .GetByUserOrderedByFrequencyAsync(request.UserId, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<UserErrorSummaryDto> summaries = records
            .Select(static r =>
            {
                if (TaxonomyByCode.TryGetValue(r.ErrorPatternCode, out ErrorPattern? pattern))
                {
                    return new UserErrorSummaryDto(
                        r.ErrorPatternCode,
                        pattern.NameVi,
                        pattern.NameEn,
                        r.FailedCount,
                        r.LastFailedAtUtc);
                }

                if (FallbackDisplayNames.TryGetValue(r.ErrorPatternCode, out (string NameVi, string NameEn) fallback))
                {
                    return new UserErrorSummaryDto(
                        r.ErrorPatternCode,
                        fallback.NameVi,
                        fallback.NameEn,
                        r.FailedCount,
                        r.LastFailedAtUtc);
                }

                return new UserErrorSummaryDto(
                    r.ErrorPatternCode,
                    r.ErrorPatternCode,
                    r.ErrorPatternCode,
                    r.FailedCount,
                    r.LastFailedAtUtc);
            })
            .ToList();

        return Result.Success(summaries);
    }
}
