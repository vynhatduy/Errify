using System.Text;
using System.Text.Json;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.ErrorAnalysis.Domain.Seed;
using Errify.QuestionBank.Application.Commands.ContributeQuestion;
using Errify.QuestionBank.Application.Commands.ContributeQuestionsJson;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Application.Queries.GetContributorLeaderboard;
using Errify.QuestionBank.Application.Queries.ListMyContributions;
using Errify.QuestionBank.Domain.Enums;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class QuestionContributionEndpoints
{
    private static readonly JsonSerializerOptions TemplateJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static void MapQuestionContributionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder contribGroup = endpoints.MapGroup("/api/v1/questions/contributions")
            .WithTags("Question Contributions");

        contribGroup.MapPost("/", ContributeSingleAsync).RequireAuthorization();
        contribGroup.MapPost("/import", ContributeJsonAsync).RequireAuthorization();
        contribGroup.MapGet("/mine", ListMineAsync).RequireAuthorization();
        contribGroup.MapGet("/template", DownloadTemplate).AllowAnonymous();

        endpoints.MapGet("/api/v1/questions/catalog", GetCatalog)
            .WithTags("Question Catalog")
            .AllowAnonymous();

        endpoints.MapGet("/api/v1/leaderboards/contributors", GetContributorLeaderboardAsync)
            .WithTags("Leaderboards")
            .AllowAnonymous();
    }

    private static async Task<IResult> ContributeSingleAsync(
        ContributeQuestionHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        string contributorName = httpContext.User.GetDisplayName();

        Result<AdminQuestionDto> result = await dispatcher.SendAsync(
            new ContributeQuestionCommand(
                userId,
                contributorName,
                request.Content,
                request.ContentLevel,
                request.ExplanationVi,
                request.AnswerOptions,
                request.ErrorPatternCodes,
                request.ExternalKey),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Invalid Contribution", httpContext)
            : Results.Created($"/api/v1/questions/contributions/{result.Value.Id}", result.Value);
    }

    private static async Task<IResult> ContributeJsonAsync(
        HttpContext httpContext,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        string contributorName = httpContext.User.GetDisplayName();
        string rawJson = await ReadJsonPayloadAsync(httpContext.Request, cancellationToken);

        Result<ImportQuestionsResultDto> result = await dispatcher.SendAsync(
            new ContributeQuestionsJsonCommand(userId, contributorName, rawJson),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "Invalid Contribution JSON", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> ListMineAsync(
        int? skip,
        int? take,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<IReadOnlyList<AdminQuestionDto>> result = await dispatcher.SendAsync(
            new ListMyContributionsQuery(userId, skip ?? 0, take ?? 50),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static IResult DownloadTemplate()
    {
        var templateObject = new
        {
            questions = new object[]
            {
                new
                {
                    content = "My colleague ___ to the Hanoi office every Monday morning.",
                    contentLevel = "A2",
                    explanationVi = "Chủ ngữ 'My colleague' là ngôi thứ ba số ít ở thì hiện tại đơn (có 'every Monday morning'), nên động từ 'commute' phải chia thành 'commutes'.",
                    answerOptions = new object[]
                    {
                        new { text = "commutes", isCorrect = true },
                        new { text = "commute", isCorrect = false },
                        new { text = "commuting", isCorrect = false },
                        new { text = "commuted", isCorrect = false }
                    },
                    errorPatternCodes = new[] { "THIRD_PERSON_S_MISSING" }
                },
                new
                {
                    content = "We ___ this CRM platform since January last year.",
                    contentLevel = "B1",
                    explanationVi = "Cụm thời gian 'since January last year' diễn tả hành động bắt đầu trong quá khứ và kéo dài đến hiện tại nên dùng thì hiện tại hoàn thành 'have used'.",
                    answerOptions = new object[]
                    {
                        new { text = "have used", isCorrect = true },
                        new { text = "used", isCorrect = false },
                        new { text = "use", isCorrect = false },
                        new { text = "are using", isCorrect = false }
                    },
                    errorPatternCodes = new[] { "PERFECT_VS_PAST_SIMPLE", "FOR_SINCE_CONFUSION" }
                }
            }
        };

        string json = JsonSerializer.Serialize(templateObject, TemplateJsonOptions);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        return Results.File(bytes, "application/json; charset=utf-8", "errify-question-template.json");
    }

    private static IResult GetCatalog()
    {
        var skillsByCode = StarterTaxonomyV1.Skills.ToDictionary(static s => s.Code, StringComparer.Ordinal);
        var errorPatterns = StarterTaxonomyV1.ErrorPatterns
            .Select(p =>
            {
                string? primarySkillCode = p.SkillCodes.FirstOrDefault();
                Errify.ErrorAnalysis.Domain.Entities.Skill? skill = primarySkillCode is not null && skillsByCode.TryGetValue(primarySkillCode, out Errify.ErrorAnalysis.Domain.Entities.Skill? found)
                    ? found
                    : null;

                return new ErrorPatternCatalogItem(
                    p.Code,
                    p.NameVi,
                    p.NameEn,
                    p.DescriptionVi,
                    skill?.NameVi ?? "Ngữ pháp chung",
                    skill?.Category ?? "Grammar",
                    p.Severity);
            })
            .ToList();

        return Results.Ok(new QuestionCatalogResponse(errorPatterns, QuestionTopicCatalog.Topics));
    }

    private static async Task<IResult> GetContributorLeaderboardAsync(
        int? top,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<ContributorLeaderboardDto> result = await dispatcher.SendAsync(
            new GetContributorLeaderboardQuery(top ?? 50),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<string> ReadJsonPayloadAsync(HttpRequest request, CancellationToken cancellationToken)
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

    private sealed record ContributeQuestionHttpRequest(
        string Content,
        ContentLevel ContentLevel,
        string ExplanationVi,
        IReadOnlyList<AnswerOptionInput> AnswerOptions,
        IReadOnlyList<string> ErrorPatternCodes,
        string? ExternalKey = null);

    private sealed record ErrorPatternCatalogItem(
        string Code,
        string NameVi,
        string NameEn,
        string DescriptionVi,
        string SkillNameVi,
        string Category,
        int Severity);

    private sealed record QuestionCatalogResponse(
        IReadOnlyList<ErrorPatternCatalogItem> ErrorPatterns,
        IReadOnlyList<TopicOptionDto> Topics);
}
