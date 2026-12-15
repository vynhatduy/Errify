using System.Text.Json;
using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.ImportAdminReflexQuestions;

public sealed record ImportAdminReflexQuestionsCommand(
    string RawJson,
    bool OverwriteExisting = false)
    : IRequest<Result<ImportReflexQuestionsResultDto>>;

public sealed class ImportAdminReflexQuestionsCommandHandler
    : IRequestHandler<ImportAdminReflexQuestionsCommand, Result<ImportReflexQuestionsResultDto>>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IReflexQuestionRepository _repository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ImportAdminReflexQuestionsCommandHandler(
        IReflexQuestionRepository repository,
        IQuestionBankUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<ImportReflexQuestionsResultDto>> HandleAsync(
        ImportAdminReflexQuestionsCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RawJson))
        {
            return Result.Failure<ImportReflexQuestionsResultDto>(QuestionBankErrors.InvalidJsonPayload);
        }

        List<ImportReflexItemPayload>? items = ParseItems(request.RawJson);
        if (items is null)
        {
            return Result.Failure<ImportReflexQuestionsResultDto>(QuestionBankErrors.InvalidJsonPayload);
        }

        if (items.Count == 0)
        {
            return Result.Failure<ImportReflexQuestionsResultDto>(QuestionBankErrors.EmptyImportBatch);
        }

        if (items.Count > 1200)
        {
            return Result.Failure<ImportReflexQuestionsResultDto>(QuestionBankErrors.ReflexBatchTooLarge);
        }

        var externalKeys = items
            .Select(static i => i.ExternalKey?.Trim())
            .Where(static k => !string.IsNullOrWhiteSpace(k))
            .Select(static k => k!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        IReadOnlyDictionary<string, ReflexQuestion> existingByKey = request.OverwriteExisting && externalKeys.Count > 0
            ? await _repository.GetByExternalKeysAsync(externalKeys, cancellationToken).ConfigureAwait(false)
            : new Dictionary<string, ReflexQuestion>(StringComparer.OrdinalIgnoreCase);

        IReadOnlySet<string> existingKeys = !request.OverwriteExisting && externalKeys.Count > 0
            ? await _repository.GetExistingExternalKeysAsync(externalKeys, cancellationToken).ConfigureAwait(false)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        var toInsert = new List<ReflexQuestion>();
        var errors = new List<ImportReflexQuestionErrorDto>();
        var seenBatchKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenBatchSignatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int skippedDuplicates = 0;
        int updatedCount = 0;

        for (int i = 0; i < items.Count; i++)
        {
            ImportReflexItemPayload item = items[i];
            if (!Enum.TryParse<ReflexTenseGroup>(item.TenseGroup?.Trim(), ignoreCase: true, out ReflexTenseGroup tenseGroup) ||
                !Enum.IsDefined(tenseGroup))
            {
                errors.Add(new ImportReflexQuestionErrorDto(
                    i,
                    $"TenseGroup phải là một trong các giá trị: {string.Join(", ", Enum.GetNames<ReflexTenseGroup>())}."));
                continue;
            }

            string? normalizedKey = string.IsNullOrWhiteSpace(item.ExternalKey) ? null : item.ExternalKey.Trim();
            if (normalizedKey is not null && !seenBatchKeys.Add(normalizedKey))
            {
                skippedDuplicates++;
                continue;
            }

            if (normalizedKey is not null && !request.OverwriteExisting && existingKeys.Contains(normalizedKey))
            {
                skippedDuplicates++;
                continue;
            }

            if (normalizedKey is not null &&
                request.OverwriteExisting &&
                existingByKey.TryGetValue(normalizedKey, out ReflexQuestion? existingEntity))
            {
                try
                {
                    existingEntity.Update(
                        item.SentenceTemplate ?? string.Empty,
                        item.BaseVerb ?? string.Empty,
                        item.CorrectAnswer ?? string.Empty,
                        item.SignalTag ?? string.Empty,
                        tenseGroup,
                        item.RuleVi ?? string.Empty,
                        item.IsIrregular,
                        now,
                        normalizedKey);
                    updatedCount++;
                }
                catch (DomainException ex)
                {
                    errors.Add(new ImportReflexQuestionErrorDto(i, ex.Message));
                }

                continue;
            }

            try
            {
                var entity = ReflexQuestion.Create(
                    Guid.NewGuid(),
                    item.SentenceTemplate ?? string.Empty,
                    item.BaseVerb ?? string.Empty,
                    item.CorrectAnswer ?? string.Empty,
                    item.SignalTag ?? string.Empty,
                    tenseGroup,
                    item.RuleVi ?? string.Empty,
                    item.IsIrregular,
                    now,
                    normalizedKey);

                string signature = $"{entity.SentenceTemplate}|{entity.BaseVerb}|{entity.SignalTag}";
                if (!seenBatchSignatures.Add(signature) ||
                    await _repository.ExistsDuplicateAsync(
                        entity.SentenceTemplate,
                        entity.BaseVerb,
                        entity.SignalTag,
                        excludeId: null,
                        cancellationToken).ConfigureAwait(false))
                {
                    skippedDuplicates++;
                    continue;
                }

                toInsert.Add(entity);
            }
            catch (DomainException ex)
            {
                errors.Add(new ImportReflexQuestionErrorDto(i, ex.Message));
            }
        }

        if (toInsert.Count > 0)
        {
            await _repository.AddRangeAsync(toInsert, cancellationToken).ConfigureAwait(false);
        }

        if (toInsert.Count > 0 || updatedCount > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return Result.Success(new ImportReflexQuestionsResultDto(
            toInsert.Count + updatedCount,
            skippedDuplicates,
            errors));
    }

    private static List<ImportReflexItemPayload>? ParseItems(string rawJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                return JsonSerializer.Deserialize<List<ImportReflexItemPayload>>(rawJson, JsonOptions);
            }

            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("questions", out JsonElement questionsProp) &&
                questionsProp.ValueKind == JsonValueKind.Array)
            {
                return JsonSerializer.Deserialize<List<ImportReflexItemPayload>>(questionsProp.GetRawText(), JsonOptions);
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record ImportReflexItemPayload(
        string? SentenceTemplate,
        string? BaseVerb,
        string? CorrectAnswer,
        string? SignalTag,
        string? TenseGroup,
        string? RuleVi,
        bool IsIrregular = false,
        string? ExternalKey = null);
}
