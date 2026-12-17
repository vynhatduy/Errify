using System.Text.Json;
using Errify.QuestionBank.Contracts;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace Errify.QuestionBank.Infrastructure.Contracts;

/// <summary>
/// Distributed-cache decorator for <see cref="IQuestionBankGateway"/> that caches read-only
/// AI tutor question context in Redis/IDistributedCache to reduce repeated PostgreSQL round-trips.
/// </summary>
public sealed class CachedQuestionBankGateway : IQuestionBankGateway
{
    private static readonly TimeSpan TutorContextCacheTtl = TimeSpan.FromMinutes(15);
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly IQuestionBankGateway _inner;
    private readonly IDistributedCache _cache;
    private readonly ILogger<CachedQuestionBankGateway> _logger;

    public CachedQuestionBankGateway(
        IQuestionBankGateway inner,
        IDistributedCache cache,
        ILogger<CachedQuestionBankGateway> logger)
    {
        _inner = inner;
        _cache = cache;
        _logger = logger;
    }

    public Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsAsync(
        int count,
        string? contentLevel = null,
        CancellationToken cancellationToken = default)
        => _inner.GetRandomQuestionsAsync(count, contentLevel, cancellationToken);

    public Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsByPatternAsync(
        string errorPatternCode,
        int count,
        IReadOnlyCollection<Guid>? excludeQuestionIds = null,
        CancellationToken cancellationToken = default)
        => _inner.GetRandomQuestionsByPatternAsync(errorPatternCode, count, excludeQuestionIds, cancellationToken);

    public Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsByPatternAsync(
        string errorPatternCode,
        int count,
        IReadOnlyCollection<Guid>? excludeQuestionIds,
        string? contentLevel,
        CancellationToken cancellationToken = default)
        => _inner.GetRandomQuestionsByPatternAsync(errorPatternCode, count, excludeQuestionIds, contentLevel, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, QuestionPromptContract>> GetPromptsByIdsAsync(
        IReadOnlyCollection<Guid> questionIds,
        CancellationToken cancellationToken = default)
        => _inner.GetPromptsByIdsAsync(questionIds, cancellationToken);

    public Task<QuestionEvaluationContract?> EvaluateAnswerAsync(
        Guid questionId,
        Guid submittedAnswerOptionId,
        CancellationToken cancellationToken = default)
        => _inner.EvaluateAnswerAsync(questionId, submittedAnswerOptionId, cancellationToken);

    public async Task<QuestionTutorContextContract?> GetTutorContextAsync(
        Guid questionId,
        CancellationToken cancellationToken = default)
    {
        if (questionId == Guid.Empty)
        {
            return null;
        }

        string cacheKey = BuildTutorContextCacheKey(questionId);

        try
        {
            byte[]? cachedBytes = await _cache.GetAsync(cacheKey, cancellationToken).ConfigureAwait(false);
            if (cachedBytes is { Length: > 0 })
            {
                QuestionTutorContextContract? cached = JsonSerializer.Deserialize<QuestionTutorContextContract>(
                    cachedBytes,
                    SerializerOptions);

                if (cached is not null)
                {
                    return cached;
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Failed reading cached tutor context for question {QuestionId}; falling back to database.",
                questionId);
        }

        QuestionTutorContextContract? loaded = await _inner
            .GetTutorContextAsync(questionId, cancellationToken)
            .ConfigureAwait(false);

        if (loaded is null)
        {
            return null;
        }

        try
        {
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(loaded, SerializerOptions);
            var options = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TutorContextCacheTtl
            };

            await _cache.SetAsync(cacheKey, payload, options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Failed caching tutor context for question {QuestionId}; continuing with uncached result.",
                questionId);
        }

        return loaded;
    }

    public Task<IReadOnlyList<ReflexQuestionPromptContract>> GetReflexClusteredQuestionsAsync(
        IReadOnlyList<string>? preferredErrorPatternCodes,
        int clusterCount,
        int questionsPerCluster,
        string? contentLevel = null,
        CancellationToken cancellationToken = default)
        => _inner.GetReflexClusteredQuestionsAsync(
            preferredErrorPatternCodes,
            clusterCount,
            questionsPerCluster,
            contentLevel,
            cancellationToken);

    public Task<IReadOnlyList<ReflexQuestionPromptContract>> GetReflexClusteredQuestionsAsync(
        IReadOnlyList<string>? preferredErrorPatternCodes,
        int clusterCount,
        int questionsPerCluster,
        string? contentLevel,
        int? totalQuestions,
        string? tenseGroup,
        CancellationToken cancellationToken = default)
        => _inner.GetReflexClusteredQuestionsAsync(
            preferredErrorPatternCodes,
            clusterCount,
            questionsPerCluster,
            contentLevel,
            totalQuestions,
            tenseGroup,
            cancellationToken);

    public Task<ReflexQuestionEvaluationContract?> EvaluateReflexAttemptAsync(
        Guid questionId,
        string? submittedText,
        Guid? submittedAnswerOptionId,
        CancellationToken cancellationToken = default)
        => _inner.EvaluateReflexAttemptAsync(questionId, submittedText, submittedAnswerOptionId, cancellationToken);

    private static string BuildTutorContextCacheKey(Guid questionId)
        => $"questionbank:tutor-context:{questionId:N}";
}
