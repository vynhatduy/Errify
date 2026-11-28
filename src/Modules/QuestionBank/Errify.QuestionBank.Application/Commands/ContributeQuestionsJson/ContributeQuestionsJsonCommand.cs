using System.Text.Json;
using System.Text.Json.Serialization;
using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.ContributeQuestionsJson;

public sealed record ContributeQuestionsJsonCommand(
    Guid ContributorUserId,
    string ContributorName,
    string RawJson) : IRequest<Result<ImportQuestionsResultDto>>;

public sealed class ContributeQuestionsJsonCommandHandler
    : IRequestHandler<ContributeQuestionsJsonCommand, Result<ImportQuestionsResultDto>>
{
    private const int MaxBatchSize = 100;

    private static readonly JsonSerializerOptions ImportJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IQuestionRepository _repository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ContributeQuestionsJsonCommandHandler(
        IQuestionRepository repository,
        IQuestionBankUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<ImportQuestionsResultDto>> HandleAsync(
        ContributeQuestionsJsonCommand request,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseImportItems(request.RawJson, out List<ContributeJsonItem>? items))
        {
            return Result.Failure<ImportQuestionsResultDto>(QuestionBankErrors.InvalidJsonPayload);
        }

        if (items.Count == 0)
        {
            return Result.Failure<ImportQuestionsResultDto>(QuestionBankErrors.EmptyImportBatch);
        }

        if (items.Count > MaxBatchSize)
        {
            return Result.Failure<ImportQuestionsResultDto>(QuestionBankErrors.BatchTooLarge);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        var createdQuestions = new List<Question>(items.Count);

        foreach (ContributeJsonItem item in items)
        {
            List<AnswerOption> options = QuestionMappings.ToDomainOptions(item.AnswerOptions);
            List<ErrorPatternCode> patterns = QuestionMappings.ToDomainPatterns(item.ErrorPatternCodes);

            // ExternalKey is intentionally omitted for user contributions to avoid colliding with Admin keys.
            Question created = Question.CreateContribution(
                Guid.NewGuid(),
                item.Content ?? string.Empty,
                item.ContentLevel,
                item.ExplanationVi ?? string.Empty,
                options,
                patterns,
                request.ContributorUserId,
                request.ContributorName,
                now);

            createdQuestions.Add(created);
        }

        await _repository.AddRangeAsync(createdQuestions, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        List<AdminQuestionDto> dtos = createdQuestions.Select(static q => q.ToAdminDto()).ToList();
        return Result.Success(new ImportQuestionsResultDto(dtos.Count, UpdatedCount: 0, dtos));
    }

    private static bool TryParseImportItems(string rawJson, out List<ContributeJsonItem> items)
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
                List<ContributeJsonItem>? parsedList =
                    document.RootElement.Deserialize<List<ContributeJsonItem>>(ImportJsonOptions);
                if (parsedList is null)
                {
                    return false;
                }

                items = parsedList;
                return true;
            }

            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                ContributeJsonEnvelope? envelope =
                    document.RootElement.Deserialize<ContributeJsonEnvelope>(ImportJsonOptions);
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

    private sealed record ContributeJsonEnvelope(List<ContributeJsonItem>? Questions);

    private sealed record ContributeJsonItem(
        string? Content,
        ContentLevel ContentLevel,
        string? ExplanationVi,
        IReadOnlyList<AnswerOptionInput>? AnswerOptions,
        IReadOnlyList<string>? ErrorPatternCodes);
}
