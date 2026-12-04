using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Queries.ListAdminReflexQuestions;

public sealed record ListAdminReflexQuestionsQuery(
    string? SignalTag = null,
    string? TenseGroup = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IRequest<Result<AdminReflexQuestionPageDto>>;

public sealed class ListAdminReflexQuestionsQueryHandler
    : IRequestHandler<ListAdminReflexQuestionsQuery, Result<AdminReflexQuestionPageDto>>
{
    private readonly IReflexQuestionRepository _repository;

    public ListAdminReflexQuestionsQueryHandler(IReflexQuestionRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<AdminReflexQuestionPageDto>> HandleAsync(
        ListAdminReflexQuestionsQuery request,
        CancellationToken cancellationToken = default)
    {
        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 1, 100);

        ReflexTenseGroup? parsedTense = null;
        if (!string.IsNullOrWhiteSpace(request.TenseGroup) &&
            Enum.TryParse<ReflexTenseGroup>(request.TenseGroup.Trim(), ignoreCase: true, out ReflexTenseGroup t) &&
            Enum.IsDefined(t))
        {
            parsedTense = t;
        }

        (IReadOnlyList<ReflexQuestion> items, int totalCount) = await _repository
            .GetPagedAsync(request.SignalTag, parsedTense, request.Search, page, pageSize, cancellationToken)
            .ConfigureAwait(false);

        List<AdminReflexQuestionDto> dtos = items
            .Select(MapToDto)
            .ToList();

        return Result.Success(new AdminReflexQuestionPageDto(dtos, totalCount, page, pageSize));
    }

    internal static AdminReflexQuestionDto MapToDto(ReflexQuestion q) => new(
        q.Id,
        q.SentenceTemplate,
        q.BaseVerb,
        q.CorrectAnswer,
        q.SignalTag,
        q.TenseGroup.ToString(),
        q.RuleVi,
        q.IsIrregular,
        q.ExternalKey,
        q.CreatedAtUtc,
        q.UpdatedAtUtc);
}
