using System.Security.Claims;
using System.Text;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.QuestionBank.Application;
using Errify.QuestionBank.Application.Commands.ApproveQuestion;
using Errify.QuestionBank.Application.Commands.CreateQuestion;
using Errify.QuestionBank.Application.Commands.DeleteQuestion;
using Errify.QuestionBank.Application.Commands.GenerateQuestions;
using Errify.QuestionBank.Application.Commands.ImportQuestions;
using Errify.QuestionBank.Application.Commands.ImportSampleQuestions;
using Errify.QuestionBank.Application.Commands.RejectQuestion;
using Errify.QuestionBank.Application.Commands.UpdateQuestion;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Application.Queries.GetAdminQuestionById;
using Errify.QuestionBank.Application.Queries.GetAdminQuestionStats;
using Errify.QuestionBank.Application.Queries.GetSampleSeedStatus;
using Errify.QuestionBank.Application.Queries.ListAdminQuestions;
using Errify.QuestionBank.Application.Queries.SearchAdminQuestions;
using Errify.QuestionBank.Application.SampleSeed;
using Errify.QuestionBank.Domain.Enums;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class AdminQuestionEndpoints
{
    public static RouteGroupBuilder MapAdminQuestionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/admin/questions")
            .WithTags("Admin Questions")
            .RequireAuthorization("AdminOnly");

        group.MapPost("/", CreateAsync);
        group.MapPost("/import", ImportAsync);
        group.MapGet("/sample-seed", GetSampleSeedStatusAsync);
        group.MapPost("/sample-seed/import", ImportSampleSeedAsync);
        group.MapPost("/generate", GenerateAsync);
        group.MapGet("/stats", GetStatsAsync);
        group.MapGet("/paged", SearchPagedAsync);
        group.MapGet("/", ListAsync);
        group.MapGet("/{id:guid}", GetByIdAsync);
        group.MapPut("/{id:guid}", UpdateAsync);
        group.MapPost("/{id:guid}/approve", ApproveAsync);
        group.MapPost("/{id:guid}/reject", RejectAsync);
        group.MapDelete("/{id:guid}", DeleteAsync);

        return group;
    }

    private static async Task<IResult> CreateAsync(
        CreateQuestionHttpRequest request,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<AdminQuestionDto> result = await dispatcher.SendAsync(
            new CreateQuestionCommand(
                request.Content,
                request.ContentLevel,
                request.ExplanationVi,
                request.AnswerOptions,
                request.ErrorPatternCodes,
                request.ExternalKey),
            cancellationToken);

        return Results.Created($"/api/v1/admin/questions/{result.Value.Id}", result.Value);
    }

    private static async Task<IResult> ImportAsync(
        HttpContext httpContext,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        string rawJson = await ReadImportJsonAsync(httpContext.Request, cancellationToken);

        Result<ImportQuestionsResultDto> result = await dispatcher.SendAsync(
            new ImportQuestionsCommand(rawJson),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "Invalid Import Payload", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> GetSampleSeedStatusAsync(
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<SampleSeedStatusDto> result = await dispatcher.SendAsync(
            new GetSampleSeedStatusQuery(),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> ImportSampleSeedAsync(
        HttpContext httpContext,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid adminUserId))
        {
            return Results.Unauthorized();
        }

        string adminEmail = httpContext.User.FindFirstValue(ClaimTypes.Email)
            ?? httpContext.User.FindFirstValue("email")
            ?? "admin@errify.local";

        Result<ImportSampleQuestionsResultDto> result = await dispatcher.SendAsync(
            new ImportSampleQuestionsCommand(adminUserId, adminEmail),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = string.Equals(
                result.Error.Code,
                QuestionBankErrors.SampleSeedAlreadyImported.Code,
                StringComparison.Ordinal)
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status400BadRequest;

            string title = statusCode == StatusCodes.Status409Conflict
                ? "Sample Seed Already Imported"
                : "Sample Seed Validation Failed";

            return ProblemResultMapper.ToProblem(result.Error, statusCode, title, httpContext);
        }

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GenerateAsync(
        GenerateQuestionsHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<GenerateQuestionsResultDto> result = await dispatcher.SendAsync(
            new GenerateQuestionsCommand(
                request.ErrorPatternCode ?? string.Empty,
                request.ContentLevel,
                request.Count,
                request.Topic,
                request.Persist,
                request.ErrorPatternCodes),
            cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(
                result.Error,
                StatusCodes.Status400BadRequest,
                "Invalid Generation Request",
                httpContext);
        }

        return result.Value.Persisted
            ? Results.Created("/api/v1/admin/questions", result.Value)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> GetStatsAsync(
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<AdminQuestionStatsDto> result = await dispatcher.SendAsync(
            new GetAdminQuestionStatsQuery(),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> SearchPagedAsync(
        string? search,
        ContentLevel? level,
        QuestionSource? source,
        string? errorPattern,
        string? sortBy,
        string? sortDir,
        int? skip,
        int? take,
        QuestionApprovalStatus? approvalStatus,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<AdminQuestionsPageDto> result = await dispatcher.SendAsync(
            new SearchAdminQuestionsQuery(
                search,
                level,
                source,
                errorPattern,
                sortBy,
                sortDir,
                skip ?? 0,
                take ?? 20,
                approvalStatus),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> ListAsync(
        int? skip,
        int? take,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AdminQuestionDto>> result = await dispatcher.SendAsync(
            new ListAdminQuestionsQuery(skip ?? 0, take ?? 50),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetByIdAsync(
        Guid id,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AdminQuestionDto> result = await dispatcher.SendAsync(
            new GetAdminQuestionByIdQuery(id),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateQuestionHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AdminQuestionDto> result = await dispatcher.SendAsync(
            new UpdateQuestionCommand(
                id,
                request.Content,
                request.ContentLevel,
                request.ExplanationVi,
                request.AnswerOptions,
                request.ErrorPatternCodes),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> ApproveAsync(
        Guid id,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid reviewerUserId))
        {
            return Results.Unauthorized();
        }

        Result<AdminQuestionDto> result = await dispatcher.SendAsync(
            new ApproveQuestionCommand(id, reviewerUserId),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> RejectAsync(
        Guid id,
        RejectQuestionHttpRequest? request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid reviewerUserId))
        {
            return Results.Unauthorized();
        }

        Result<AdminQuestionDto> result = await dispatcher.SendAsync(
            new RejectQuestionCommand(id, reviewerUserId, request?.Reason),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> DeleteAsync(
        Guid id,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await dispatcher.SendAsync(
            new DeleteQuestionCommand(id),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext)
            : Results.NoContent();
    }

    private static async Task<string> ReadImportJsonAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.HasFormContentType)
        {
            IFormCollection form = await request.ReadFormAsync(cancellationToken);
            IFormFile? file = form.Files.FirstOrDefault();
            if (file is null || file.Length == 0)
            {
                return string.Empty;
            }

            await using Stream stream = file.OpenReadStream();
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return await reader.ReadToEndAsync(cancellationToken);
        }

        using var bodyReader = new StreamReader(request.Body, Encoding.UTF8);
        return await bodyReader.ReadToEndAsync(cancellationToken);
    }

    private sealed record CreateQuestionHttpRequest(
        string Content,
        ContentLevel ContentLevel,
        string ExplanationVi,
        IReadOnlyList<AnswerOptionInput> AnswerOptions,
        IReadOnlyList<string> ErrorPatternCodes,
        string? ExternalKey = null);

    private sealed record UpdateQuestionHttpRequest(
        string Content,
        ContentLevel ContentLevel,
        string ExplanationVi,
        IReadOnlyList<AnswerOptionInput> AnswerOptions,
        IReadOnlyList<string> ErrorPatternCodes);

    private sealed record GenerateQuestionsHttpRequest(
        string? ErrorPatternCode,
        ContentLevel ContentLevel,
        int Count = 3,
        string? Topic = null,
        bool Persist = true,
        IReadOnlyList<string>? ErrorPatternCodes = null);

    private sealed record RejectQuestionHttpRequest(string? Reason = null);
}
