using Errify.Learning.Application.Abstractions;
using Errify.Learning.Application.Models;
using Errify.Learning.Domain.Entities;
using Errify.Learning.Domain.Enums;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Learning.Application.Commands.StartSession;

public sealed record StartSessionCommand(
    Guid UserId,
    int QuestionCount = 5,
    string? ContentLevel = null,
    string? ErrorPatternCode = null,
    LearningSessionMode Mode = LearningSessionMode.Standard,
    Guid? SourceCardId = null) : IRequest<Result<LearningSessionDto>>;

public sealed class StartSessionCommandHandler
    : IRequestHandler<StartSessionCommand, Result<LearningSessionDto>>
{
    private const int MinQuestionCount = 1;
    private const int MaxQuestionCount = 50;

    private readonly IQuestionBankGateway _questionBankGateway;
    private readonly ILearningSessionRepository _repository;
    private readonly ILearningUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public StartSessionCommandHandler(
        IQuestionBankGateway questionBankGateway,
        ILearningSessionRepository repository,
        ILearningUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _questionBankGateway = questionBankGateway;
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<LearningSessionDto>> HandleAsync(
        StartSessionCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.QuestionCount < MinQuestionCount || request.QuestionCount > MaxQuestionCount)
        {
            return Result.Failure<LearningSessionDto>(LearningErrors.InvalidQuestionCount);
        }

        IReadOnlyList<QuestionPromptContract> prompts = !string.IsNullOrWhiteSpace(request.ErrorPatternCode)
            ? await _questionBankGateway
                .GetRandomQuestionsByPatternAsync(
                    request.ErrorPatternCode.Trim().ToUpperInvariant(),
                    request.QuestionCount,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false)
            : await _questionBankGateway
                .GetRandomQuestionsAsync(request.QuestionCount, request.ContentLevel, cancellationToken)
                .ConfigureAwait(false);

        if (prompts.Count == 0)
        {
            return Result.Failure<LearningSessionDto>(LearningErrors.InsufficientQuestionsAvailable);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        LearningSession session = LearningSession.Start(
            Guid.NewGuid(),
            request.UserId,
            prompts.Select(static p => p.QuestionId),
            now,
            request.Mode,
            request.SourceCardId,
            request.ErrorPatternCode);

        await _repository.AddAsync(session, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<Guid, QuestionPromptContract> promptsById = prompts.ToDictionary(static p => p.QuestionId);
        return Result.Success(session.ToDto(promptsById));
    }
}
