using System.Text.Json;
using System.Text.Json.Serialization;
using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.ImportQuestions;

public sealed record ImportQuestionsCommand(string RawJson) : IRequest<Result<ImportQuestionsResultDto>>;

public sealed class ImportQuestionsCommandHandler
    : IRequestHandler<ImportQuestionsCommand, Result<ImportQuestionsResultDto>>
{
    private static readonly JsonSerializerOptions ImportJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IQuestionRepository _repository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ImportQuestionsCommandHandler(
        IQuestionRepository repository,
        IQuestionBankUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<ImportQuestionsResultDto>> HandleAsync(
        ImportQuestionsCommand request,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseImportItems(request.RawJson, out List<ImportQuestionItem>? items))
        {
            return Result.Failure<ImportQuestionsResultDto>(QuestionBankErrors.InvalidJsonPayload);
        }

        if (items.Count == 0)
        {
            return Result.Failure<ImportQuestionsResultDto>(QuestionBankErrors.EmptyImportBatch);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        int createdCount = 0;
        int updatedCount = 0;
        var results = new List<AdminQuestionDto>(items.Count);
        var seenInBatch = new Dictionary<string, Question>(StringComparer.Ordinal);

        foreach (ImportQuestionItem item in items)
        {
            List<AnswerOption> options = QuestionMappings.ToDomainOptions(item.AnswerOptions);
            List<ErrorPatternCode> patterns = QuestionMappings.ToDomainPatterns(item.ErrorPatternCodes);
            string? externalKey = string.IsNullOrWhiteSpace(item.ExternalKey) ? null : item.ExternalKey.Trim();

            Question? existing = await ResolveExistingAsync(externalKey, seenInBatch, cancellationToken)
                .ConfigureAwait(false);

            if (existing is not null)
            {
                existing.UpdateContent(
                    item.Content ?? string.Empty,
                    item.ContentLevel,
                    item.ExplanationVi ?? string.Empty,
                    options,
                    patterns,
                    now);

                updatedCount++;
                results.Add(existing.ToAdminDto());
                continue;
            }

            Question created = Question.Create(
                Guid.NewGuid(),
                item.Content ?? string.Empty,
                item.ContentLevel,
                item.ExplanationVi ?? string.Empty,
                QuestionSource.JsonImport,
                options,
                patterns,
                now,
                externalKey);

            if (externalKey is not null)
            {
                seenInBatch[externalKey] = created;
            }

            await _repository.AddAsync(created, cancellationToken).ConfigureAwait(false);
            createdCount++;
            results.Add(created.ToAdminDto());
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(new ImportQuestionsResultDto(createdCount, updatedCount, results));
    }

    private async Task<Question?> ResolveExistingAsync(
        string? externalKey,
        Dictionary<string, Question> seenInBatch,
        CancellationToken cancellationToken)
    {
        if (externalKey is null)
        {
            return null;
        }

        if (seenInBatch.TryGetValue(externalKey, out Question? cached))
        {
            return cached;
        }

        Question? existing = await _repository.GetByExternalKeyAsync(externalKey, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            seenInBatch[externalKey] = existing;
        }

        return existing;
    }

    private static bool TryParseImportItems(string rawJson, out List<ImportQuestionItem> items)
    {
        items = [];
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return false;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(rawJson);
            if (document.RootElement.ValueKind == JsonValueKind.Array)
            {
                List<ImportQuestionItem>? parsedList =
                    document.RootElement.Deserialize<List<ImportQuestionItem>>(ImportJsonOptions);
                if (parsedList is null)
                {
                    return false;
                }

                items = parsedList;
                return true;
            }

            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                ImportQuestionsEnvelope? envelope =
                    document.RootElement.Deserialize<ImportQuestionsEnvelope>(ImportJsonOptions);
                if (envelope?.Questions is null)
                {
                    return false;
                }

                items = envelope.Questions;
                return true;
            }

            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private sealed record ImportQuestionsEnvelope(List<ImportQuestionItem>? Questions);

    private sealed record ImportQuestionItem(
        string? ExternalKey,
        string? Content,
        ContentLevel ContentLevel,
        string? ExplanationVi,
        IReadOnlyList<AnswerOptionInput>? AnswerOptions,
        IReadOnlyList<string>? ErrorPatternCodes);
}
