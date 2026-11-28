using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Queries.SearchAdminQuestions;

public sealed record SearchAdminQuestionsQuery(
    string? Search = null,
    ContentLevel? ContentLevel = null,
    QuestionSource? Source = null,
    string? ErrorPatternCode = null,
    string? SortBy = "updatedAt",
    string? SortDir = "desc",
    int Skip = 0,
    int Take = 20) : IRequest<Result<AdminQuestionsPageDto>>;

public sealed class SearchAdminQuestionsQueryHandler
    : IRequestHandler<SearchAdminQuestionsQuery, Result<AdminQuestionsPageDto>>
{
    private readonly IQuestionRepository _repository;

    public SearchAdminQuestionsQueryHandler(IQuestionRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<AdminQuestionsPageDto>> HandleAsync(
        SearchAdminQuestionsQuery request,
        CancellationToken cancellationToken = default)
    {
        int skip = Math.Max(0, request.Skip);
        int take = Math.Clamp(request.Take, 1, 100);

        (IReadOnlyList<Question> items, int totalCount, int filteredCount) = await _repository
            .SearchPagedAsync(
                request.Search,
                request.ContentLevel,
                request.Source,
                request.ErrorPatternCode,
                request.SortBy,
                request.SortDir,
                skip,
                take,
                cancellationToken)
            .ConfigureAwait(false);

        List<AdminQuestionDto> dtos = items
            .Select(static q => q.ToAdminDto())
            .ToList();

        return Result.Success(new AdminQuestionsPageDto(dtos, totalCount, filteredCount));
    }
}
