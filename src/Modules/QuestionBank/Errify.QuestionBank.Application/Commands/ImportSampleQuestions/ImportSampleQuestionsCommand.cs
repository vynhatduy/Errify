using System.Security.Cryptography;
using System.Text;
using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Application.SampleSeed;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.ImportSampleQuestions;

public sealed record ImportSampleQuestionsCommand(
    Guid AdminUserId,
    string AdminEmail) : IRequest<Result<ImportSampleQuestionsResultDto>>;

public sealed class ImportSampleQuestionsCommandHandler
    : IRequestHandler<ImportSampleQuestionsCommand, Result<ImportSampleQuestionsResultDto>>
{
    private const int BatchSize = 1000;

    private readonly ISampleQuestionSeedProvider _seedProvider;
    private readonly ISampleSeedImportRepository _seedImportRepository;
    private readonly IQuestionRepository _questionRepository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ImportSampleQuestionsCommandHandler(
        ISampleQuestionSeedProvider seedProvider,
        ISampleSeedImportRepository seedImportRepository,
        IQuestionRepository questionRepository,
        IQuestionBankUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _seedProvider = seedProvider;
        _seedImportRepository = seedImportRepository;
        _questionRepository = questionRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<ImportSampleQuestionsResultDto>> HandleAsync(
        ImportSampleQuestionsCommand request,
        CancellationToken cancellationToken = default)
    {
        SampleSeedImport? existing = await _seedImportRepository
            .GetBySeedKeyAsync(SampleQuestionSeedCatalog.SeedKey, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            return Result.Failure<ImportSampleQuestionsResultDto>(QuestionBankErrors.SampleSeedAlreadyImported);
        }

        IReadOnlyList<SampleSeedQuestionItem> seedItems = _seedProvider.GetQuestions();
        bool requireCompleteCatalog = seedItems.Count == SampleQuestionSeedCatalog.ExpectedTotalCount;
        SampleSeedValidationReport validation = SampleQuestionSeedValidator.Validate(
            seedItems,
            requireCompleteCatalog: requireCompleteCatalog);

        if (seedItems.Count == 0 || !validation.IsValid)
        {
            string firstError = validation.Issues.Count > 0
                ? $" ({validation.Issues[0].RuleCode}: {validation.Issues[0].Message})"
                : string.Empty;

            return Result.Failure<ImportSampleQuestionsResultDto>(new Error(
                QuestionBankErrors.SampleSeedInvalid.Code,
                QuestionBankErrors.SampleSeedInvalid.Message + firstError));
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var marker = SampleSeedImport.Create(
                CreateDeterministicGuid($"Errify.QuestionBank.SampleSeedImport:{SampleQuestionSeedCatalog.SeedKey}"),
                SampleQuestionSeedCatalog.SeedKey,
                request.AdminUserId,
                request.AdminEmail,
                now,
                questionCount: 0);

            bool insertedMarker = await _seedImportRepository
                .TryInsertMarkerAsync(marker, ct)
                .ConfigureAwait(false);

            if (!insertedMarker)
            {
                return Result.Failure<ImportSampleQuestionsResultDto>(QuestionBankErrors.SampleSeedAlreadyImported);
            }

            List<string> allKeys = seedItems.Select(static x => x.ExternalKey).ToList();
            HashSet<string> existingKeys = await _questionRepository
                .GetExistingExternalKeysAsync(allKeys, ct)
                .ConfigureAwait(false);

            int createdCount = 0;
            int skippedCount = 0;
            var batch = new List<Question>(BatchSize);

            foreach (SampleSeedQuestionItem item in seedItems)
            {
                if (existingKeys.Contains(item.ExternalKey))
                {
                    skippedCount++;
                    continue;
                }

                Question question = BuildQuestion(item, now);
                batch.Add(question);
                createdCount++;

                if (batch.Count >= BatchSize)
                {
                    await _questionRepository.AddRangeAsync(batch, ct).ConfigureAwait(false);
                    await _unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                    _unitOfWork.ClearTracker();
                    batch.Clear();
                }
            }

            if (batch.Count > 0)
            {
                await _questionRepository.AddRangeAsync(batch, ct).ConfigureAwait(false);
                await _unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                _unitOfWork.ClearTracker();
                batch.Clear();
            }

            await _seedImportRepository
                .UpdateCountAsync(marker.Id, createdCount, ct)
                .ConfigureAwait(false);

            return Result.Success(new ImportSampleQuestionsResultDto(createdCount, skippedCount, now));
        }, cancellationToken).ConfigureAwait(false);
    }

    private static Question BuildQuestion(SampleSeedQuestionItem item, DateTimeOffset now)
    {
        Guid questionId = CreateDeterministicGuid($"Errify.QuestionBank.Question:{item.ExternalKey}");

        var options = new List<AnswerOption>(item.AnswerOptions.Count);
        for (int index = 0; index < item.AnswerOptions.Count; index++)
        {
            AnswerOptionInput opt = item.AnswerOptions[index];
            Guid optionId = CreateDeterministicGuid($"Errify.QuestionBank.AnswerOption:{item.ExternalKey}:{index}");
            options.Add(AnswerOption.Create(optionId, opt.Text, opt.IsCorrect, index));
        }

        List<ErrorPatternCode> patterns = item.ErrorPatternCodes
            .Select(ErrorPatternCode.Create)
            .ToList();

        return Question.Create(
            questionId,
            item.Content,
            item.ContentLevel,
            item.ExplanationVi,
            QuestionSource.SampleSeed,
            options,
            patterns,
            now,
            item.ExternalKey);
    }

    public static Guid CreateDeterministicGuid(string input)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        Span<byte> guidBytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(guidBytes);
        guidBytes[7] = (byte)((guidBytes[7] & 0x0F) | 0x50);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);
        return new Guid(guidBytes);
    }
}
