using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Queries.StreamTutorChat;
using Errify.ErrorAnalysis.Contracts;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Contracts;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.AIIntegration;

[Trait("Category", "Unit")]
public sealed class StreamTutorChatHistoryTests
{
    [Fact]
    public async Task HandleAsync_WhenHistoryProvided_ShouldForwardHistoryToStreamingClientAndIncludeContextInstruction()
    {
        Guid userId = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        Guid questionId = Guid.NewGuid();

        IQuestionBankGateway questionGateway = Substitute.For<IQuestionBankGateway>();
        questionGateway.GetTutorContextAsync(questionId, Arg.Any<CancellationToken>())
            .Returns(new QuestionTutorContextContract(
                questionId,
                "Peter ___ proud of his team.",
                "B1",
                ["COPULA_BE"]));

        IErrorAnalysisGateway errorGateway = Substitute.For<IErrorAnalysisGateway>();
        errorGateway.GetTopErrorsAsync(userId, Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns([new UserTopErrorContract("PERFECT_TENSE", 3, DateTimeOffset.UtcNow)]);

        IUserProfileGateway profileGateway = Substitute.For<IUserProfileGateway>();
        profileGateway.GetTutorPreferencesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new UserTutorPreferencesContract("Supportive", "vi", "vi"));

        IReadOnlyList<TutorChatTurn>? capturedHistory = null;
        string? capturedSystemPrompt = null;

        IAiTutorStreamingClient streamingClient = Substitute.For<IAiTutorStreamingClient>();
        streamingClient.StreamChatAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<TutorChatTurn>?>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedSystemPrompt = callInfo.ArgAt<string>(0);
                capturedHistory = callInfo.ArgAt<IReadOnlyList<TutorChatTurn>?>(2);
                return FakeChunksAsync("Chính xác! Dùng 'since' vì 2022 là mốc thời gian.");
            });

        var handler = new StreamTutorChatQueryHandler(
            questionGateway,
            errorGateway,
            profileGateway,
            streamingClient);

        List<TutorChatTurn> history =
        [
            new("user", "I have lived here since three years sai ở đâu?"),
            new("assistant", "Dùng 'for' với khoảng thời gian. Thử điền: She has worked here ___ 2022.")
        ];

        Result<TutorStreamResponse> result = await handler.HandleAsync(
            new StreamTutorChatQuery(userId, sessionId, questionId, "since — vì 2022 là mốc thời gian", history));

        result.IsSuccess.Should().BeTrue();
        capturedHistory.Should().NotBeNull();
        capturedHistory.Should().HaveCount(2);
        capturedHistory![1].Content.Should().Contain("She has worked here ___ 2022");
        capturedSystemPrompt.Should().Contain("BÁM SÁT NGỮ CẢNH HỘI THOẠI GẦN NHẤT");
    }

    private static async IAsyncEnumerable<string> FakeChunksAsync(params string[] chunks)
    {
        foreach (string c in chunks)
        {
            await Task.Yield();
            yield return c;
        }
    }
}
