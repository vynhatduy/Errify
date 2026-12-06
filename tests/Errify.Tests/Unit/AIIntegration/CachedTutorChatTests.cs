using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Queries.StreamTutorChat;
using Errify.Api.Infrastructure;
using Errify.ErrorAnalysis.Contracts;
using Errify.QuestionBank.Contracts;
using Errify.QuestionBank.Infrastructure.Contracts;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Contracts;
using FluentAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Errify.Tests.Unit.AIIntegration;

[Trait("Category", "Unit")]
public sealed class CachedTutorChatTests
{
    [Fact]
    public async Task CachedQuestionBankGateway_GetTutorContextAsync_ShouldCacheInDistributedCacheAndAvoidSecondDbCall()
    {
        var questionId = Guid.NewGuid();
        var expected = new QuestionTutorContextContract(
            questionId,
            "She ___ to school every day.",
            "A1",
            ["THIRD_PERSON_S_MISSING"]);

        IQuestionBankGateway innerGateway = Substitute.For<IQuestionBankGateway>();
        innerGateway.GetTutorContextAsync(questionId, Arg.Any<CancellationToken>())
            .Returns(expected);

        IDistributedCache cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var sut = new CachedQuestionBankGateway(
            innerGateway,
            cache,
            NullLogger<CachedQuestionBankGateway>.Instance);

        QuestionTutorContextContract? first = await sut.GetTutorContextAsync(questionId);
        QuestionTutorContextContract? second = await sut.GetTutorContextAsync(questionId);

        first.Should().NotBeNull();
        second.Should().NotBeNull();
        first!.QuestionId.Should().Be(questionId);
        first.Content.Should().Be(expected.Content);
        first.ContentLevel.Should().Be(expected.ContentLevel);
        first.ErrorPatternCodes.Should().Equal(expected.ErrorPatternCodes);
        second!.Should().BeEquivalentTo(first);

        await innerGateway.Received(1).GetTutorContextAsync(questionId, Arg.Any<CancellationToken>());

        byte[]? cachedBytes = await cache.GetAsync($"questionbank:tutor-context:{questionId:N}");
        cachedBytes.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task StreamTutorChatQueryHandler_WithCachedQuestionBankGateway_ShouldReadQuestionContextOnceAcrossCalls()
    {
        var userId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var questionId = Guid.NewGuid();

        IQuestionBankGateway innerQuestionGateway = Substitute.For<IQuestionBankGateway>();
        innerQuestionGateway.GetTutorContextAsync(questionId, Arg.Any<CancellationToken>())
            .Returns(new QuestionTutorContextContract(
                questionId,
                "He ___ coffee every morning.",
                "A1",
                ["THIRD_PERSON_S_MISSING"]));

        IDistributedCache cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        IQuestionBankGateway cachedQuestionGateway = new CachedQuestionBankGateway(
            innerQuestionGateway,
            cache,
            NullLogger<CachedQuestionBankGateway>.Instance);

        IErrorAnalysisGateway errorGateway = Substitute.For<IErrorAnalysisGateway>();
        errorGateway.GetTopErrorsAsync(userId, 5, Arg.Any<CancellationToken>())
            .Returns([new UserTopErrorContract("THIRD_PERSON_S_MISSING", 2, DateTimeOffset.Parse("2026-12-06T09:00:00Z"))]);

        IUserProfileGateway profileGateway = Substitute.For<IUserProfileGateway>();
        profileGateway.GetTutorPreferencesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new UserTutorPreferencesContract("Gentle", "vi", "vi"));

        IAiTutorStreamingClient streamingClient = Substitute.For<IAiTutorStreamingClient>();
        streamingClient.StreamChatAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => YieldChunksAsync("Giải thích ", "ngắn gọn."));

        var handler = new StreamTutorChatQueryHandler(
            cachedQuestionGateway,
            errorGateway,
            profileGateway,
            streamingClient);

        Result<TutorStreamResponse> firstResult = await handler.HandleAsync(
            new StreamTutorChatQuery(userId, sessionId, questionId, "Vì sao sai?"));
        Result<TutorStreamResponse> secondResult = await handler.HandleAsync(
            new StreamTutorChatQuery(userId, sessionId, questionId, "Nhắc lại quy tắc."));

        firstResult.IsSuccess.Should().BeTrue();
        secondResult.IsSuccess.Should().BeTrue();
        await innerQuestionGateway.Received(1).GetTutorContextAsync(questionId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CachedQuestionBankGateway_WhenDistributedCacheThrows_ShouldFailOpenToInnerGateway()
    {
        var questionId = Guid.NewGuid();
        var expected = new QuestionTutorContextContract(
            questionId,
            "They ___ in Hanoi.",
            "A1",
            ["SUBJECT_VERB_AGREEMENT"]);

        IQuestionBankGateway innerGateway = Substitute.For<IQuestionBankGateway>();
        innerGateway.GetTutorContextAsync(questionId, Arg.Any<CancellationToken>())
            .Returns(expected);

        IDistributedCache brokenCache = Substitute.For<IDistributedCache>();
        brokenCache.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<byte[]?>(_ => throw new InvalidOperationException("Redis unavailable"));
        brokenCache.SetAsync(
                Arg.Any<string>(),
                Arg.Any<byte[]>(),
                Arg.Any<DistributedCacheEntryOptions>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => throw new InvalidOperationException("Redis unavailable"));

        var sut = new CachedQuestionBankGateway(
            innerGateway,
            brokenCache,
            NullLogger<CachedQuestionBankGateway>.Instance);

        QuestionTutorContextContract? actual = await sut.GetTutorContextAsync(questionId);

        actual.Should().NotBeNull();
        actual!.QuestionId.Should().Be(questionId);
        await innerGateway.Received(1).GetTutorContextAsync(questionId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void PostgresConnectionStringDefaults_Apply_ShouldSetMaxPoolSize200AndCommandTimeout15WhenMissing_AndPreserveExplicitValues()
    {
        string defaulted = PostgresConnectionStringDefaults.Apply(
            "Host=postgres;Port=5432;Database=errify;Username=errify;Password=secret");

        defaulted.Should().Contain("Maximum Pool Size=200");
        defaulted.Should().Contain("Command Timeout=15");

        string preserved = PostgresConnectionStringDefaults.Apply(
            "Host=postgres;Port=5432;Database=errify;Username=errify;Password=secret;Max Pool Size=120;CommandTimeout=30");

        preserved.Should().Contain("Maximum Pool Size=120");
        preserved.Should().Contain("Command Timeout=30");
    }

    private static async IAsyncEnumerable<string> YieldChunksAsync(params string[] items)
    {
        foreach (string item in items)
        {
            await Task.Yield();
            yield return item;
        }
    }
}
