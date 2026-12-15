using System.Text;
using Errify.Api.Infrastructure;
using Errify.QuestionBank.Application;
using Errify.QuestionBank.Application.Commands.CreateAdminReflexQuestion;
using Errify.QuestionBank.Application.Commands.DeleteAdminReflexQuestion;
using Errify.QuestionBank.Application.Commands.ImportAdminReflexQuestions;
using Errify.QuestionBank.Application.Commands.UpdateAdminReflexQuestion;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Application.Queries.ListAdminReflexQuestions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class AdminReflexQuestionEndpoints
{
    public static RouteGroupBuilder MapAdminReflexQuestionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/admin/reflex-questions")
            .WithTags("Admin Reflex Questions")
            .RequireAuthorization("AdminOnly");

        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync);
        group.MapPut("/{id:guid}", UpdateAsync);
        group.MapDelete("/{id:guid}", DeleteAsync);
        group.MapPost("/import", ImportAsync);

        return group;
    }

    private static async Task<IResult> ListAsync(
        string? signalTag,
        string? tenseGroup,
        string? search,
        int? page,
        int? pageSize,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<AdminReflexQuestionPageDto> result = await dispatcher.SendAsync(
            new ListAdminReflexQuestionsQuery(
                signalTag,
                tenseGroup,
                search,
                page ?? 1,
                pageSize ?? 20),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> CreateAsync(
        UpsertReflexQuestionHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AdminReflexQuestionDto> result = await dispatcher.SendAsync(
            new CreateAdminReflexQuestionCommand(
                request.SentenceTemplate,
                request.BaseVerb,
                request.CorrectAnswer,
                request.SignalTag,
                request.TenseGroup,
                request.RuleVi,
                request.IsIrregular,
                request.ExternalKey),
            cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Validation Failed", httpContext);
        }

        return Results.Created($"/api/v1/admin/reflex-questions/{result.Value.Id}", result.Value);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpsertReflexQuestionHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AdminReflexQuestionDto> result = await dispatcher.SendAsync(
            new UpdateAdminReflexQuestionCommand(
                id,
                request.SentenceTemplate,
                request.BaseVerb,
                request.CorrectAnswer,
                request.SignalTag,
                request.TenseGroup,
                request.RuleVi,
                request.IsIrregular,
                request.ExternalKey),
            cancellationToken);

        if (result.IsFailure)
        {
            int status = result.Error == QuestionBankErrors.NotFound
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status422UnprocessableEntity;
            string title = status == StatusCodes.Status404NotFound ? "Not Found" : "Validation Failed";
            return ProblemResultMapper.ToProblem(result.Error, status, title, httpContext);
        }

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> DeleteAsync(
        Guid id,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await dispatcher.SendAsync(
            new DeleteAdminReflexQuestionCommand(id),
            cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext);
        }

        return Results.NoContent();
    }

    private static async Task<IResult> ImportAsync(
        bool? overwrite,
        HttpContext httpContext,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(httpContext.Request.Body, Encoding.UTF8);
        string rawJson = await reader.ReadToEndAsync(cancellationToken);

        Result<ImportReflexQuestionsResultDto> result = await dispatcher.SendAsync(
            new ImportAdminReflexQuestionsCommand(rawJson, overwrite ?? false),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "Invalid Import Payload", httpContext)
            : Results.Ok(result.Value);
    }

    private sealed record UpsertReflexQuestionHttpRequest(
        string SentenceTemplate,
        string BaseVerb,
        string CorrectAnswer,
        string SignalTag,
        string TenseGroup,
        string RuleVi,
        bool IsIrregular = false,
        string? ExternalKey = null);
}
