using System.Net;
using System.Net.Http.Json;
using Errify.Identity.Application;
using Errify.Identity.Application.Commands.Login;
using Errify.Identity.Application.Commands.Register;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Primitives;
using NSubstitute;

namespace Errify.Tests.Unit.Security;

[Trait("Category", "Unit")]
public sealed class AuthLoginRateLimitingTests
{
    [Fact]
    public async Task LoginEndpoint_WhenExceedingFiveRequestsPerSecondFromSameIp_ShouldReturn429TooManyRequests()
    {
        IDispatcher mockDispatcher = Substitute.For<IDispatcher>();
        mockDispatcher.SendAsync(Arg.Any<LoginCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Failure<LoginResponse>(IdentityErrors.InvalidCredentials)));

        await using WebApplicationFactory<Program> factory = CreateFactory(mockDispatcher);
        using HttpClient client = factory.CreateClient();

        // Warm up host/middleware pipeline on an unrelated endpoint before measuring the 1-second fixed window.
        HttpResponseMessage warmup = await client.GetAsync("/health");
        warmup.EnsureSuccessStatusCode();

        Task<HttpResponseMessage>[] burst = Enumerable.Range(0, 6)
            .Select(_ => client.PostAsJsonAsync(
                "/api/v1/auth/login",
                new { Email = "learner@errify.local", Password = "WrongPassword123!" }))
            .ToArray();

        HttpResponseMessage[] responses = await Task.WhenAll(burst);
        HttpStatusCode[] statuses = responses.Select(static r => r.StatusCode).ToArray();

        statuses.Count(static s => s != HttpStatusCode.TooManyRequests).Should().Be(5);
        statuses.Count(static s => s == HttpStatusCode.TooManyRequests).Should().Be(1);
    }

    [Fact]
    public async Task RegisterEndpoint_WhenExceedingFiveRequestsPerSecondFromSameIp_ShouldReturn429TooManyRequests()
    {
        IDispatcher mockDispatcher = Substitute.For<IDispatcher>();
        mockDispatcher.SendAsync(Arg.Any<RegisterCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Failure<RegisterResponse>(IdentityErrors.EmailAlreadyExists)));

        await using WebApplicationFactory<Program> factory = CreateFactory(mockDispatcher);
        using HttpClient client = factory.CreateClient();

        // Warm up host/middleware pipeline on an unrelated endpoint before measuring the 1-second fixed window.
        HttpResponseMessage warmup = await client.GetAsync("/health");
        warmup.EnsureSuccessStatusCode();

        Task<HttpResponseMessage>[] burst = Enumerable.Range(0, 6)
            .Select(_ => client.PostAsJsonAsync(
                "/api/v1/auth/register",
                new { Email = "learner@errify.local", Password = "ValidPassword123!" }))
            .ToArray();

        HttpResponseMessage[] responses = await Task.WhenAll(burst);
        HttpStatusCode[] statuses = responses.Select(static r => r.StatusCode).ToArray();

        statuses.Count(static s => s != HttpStatusCode.TooManyRequests).Should().Be(5);
        statuses.Count(static s => s == HttpStatusCode.TooManyRequests).Should().Be(1);
    }

    [Fact]
    public async Task LoginEndpoint_WhenExceedingTenConcurrentRequestsAcrossDistinctIps_ShouldReturn429ForEleventhRequest()
    {
        int enteredCount = 0;
        var allTenEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        IDispatcher mockDispatcher = Substitute.For<IDispatcher>();
        mockDispatcher.SendAsync(Arg.Any<LoginCommand>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                int seq = Interlocked.Increment(ref enteredCount);
                if (seq == 10)
                {
                    allTenEntered.TrySetResult();
                }

                if (seq <= 10)
                {
                    await releaseGate.Task.WaitAsync(TimeSpan.FromSeconds(10));
                }

                return Result.Failure<LoginResponse>(IdentityErrors.InvalidCredentials);
            });

        await using WebApplicationFactory<Program> factory = CreateFactory(mockDispatcher);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage warmup = await client.GetAsync("/health");
        warmup.EnsureSuccessStatusCode();

        Task<HttpResponseMessage>[] inFlightTen = Enumerable.Range(1, 10)
            .Select(i => PostWithDistinctIpAsync(
                client,
                "/api/v1/auth/login",
                new { Email = "learner@errify.local", Password = "WrongPassword123!" },
                $"198.51.100.{i}"))
            .ToArray();

        try
        {
            await allTenEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));

            HttpResponseMessage eleventhResponse = await PostWithDistinctIpAsync(
                client,
                "/api/v1/auth/login",
                new { Email = "learner@errify.local", Password = "WrongPassword123!" },
                "198.51.100.11");

            eleventhResponse.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        }
        finally
        {
            releaseGate.TrySetResult();
        }

        HttpResponseMessage[] heldResponses = await Task.WhenAll(inFlightTen);
        heldResponses.Should().OnlyContain(static r => r.StatusCode != HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task RegisterEndpoint_WhenExceedingTenConcurrentRequestsAcrossDistinctIps_ShouldReturn429ForEleventhRequest()
    {
        int enteredCount = 0;
        var allTenEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        IDispatcher mockDispatcher = Substitute.For<IDispatcher>();
        mockDispatcher.SendAsync(Arg.Any<RegisterCommand>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                int seq = Interlocked.Increment(ref enteredCount);
                if (seq == 10)
                {
                    allTenEntered.TrySetResult();
                }

                if (seq <= 10)
                {
                    await releaseGate.Task.WaitAsync(TimeSpan.FromSeconds(10));
                }

                return Result.Failure<RegisterResponse>(IdentityErrors.EmailAlreadyExists);
            });

        await using WebApplicationFactory<Program> factory = CreateFactory(mockDispatcher);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage warmup = await client.GetAsync("/health");
        warmup.EnsureSuccessStatusCode();

        Task<HttpResponseMessage>[] inFlightTen = Enumerable.Range(1, 10)
            .Select(i => PostWithDistinctIpAsync(
                client,
                "/api/v1/auth/register",
                new { Email = "learner@errify.local", Password = "ValidPassword123!" },
                $"198.51.101.{i}"))
            .ToArray();

        try
        {
            await allTenEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));

            HttpResponseMessage eleventhResponse = await PostWithDistinctIpAsync(
                client,
                "/api/v1/auth/register",
                new { Email = "learner@errify.local", Password = "ValidPassword123!" },
                "198.51.101.11");

            eleventhResponse.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        }
        finally
        {
            releaseGate.TrySetResult();
        }

        HttpResponseMessage[] heldResponses = await Task.WhenAll(inFlightTen);
        heldResponses.Should().OnlyContain(static r => r.StatusCode != HttpStatusCode.TooManyRequests);
    }

    private static Task<HttpResponseMessage> PostWithDistinctIpAsync(
        HttpClient client,
        string path,
        object payload,
        string ip)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("X-Test-Ip", ip);
        return client.SendAsync(request);
    }

    private static WebApplicationFactory<Program> CreateFactory(IDispatcher mockDispatcher)
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("Jwt:Issuer", "Errify.RateLimitTests");
                builder.UseSetting("Jwt:Audience", "Errify.Clients");
                builder.UseSetting("Jwt:SigningKey", "errify-super-secure-rate-limit-test-key-2026");
                builder.ConfigureServices(services =>
                {
                    services.AddTransient<IStartupFilter, TestRemoteIpStartupFilter>();
                    services.RemoveAll<IDispatcher>();
                    services.AddSingleton(mockDispatcher);
                });
            });
    }

    private sealed class TestRemoteIpStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                app.Use(static (context, nextMiddleware) =>
                {
                    if (context.Request.Headers.TryGetValue("X-Test-Ip", out StringValues ipHeader) &&
                        IPAddress.TryParse(ipHeader.ToString(), out IPAddress? remoteIp))
                    {
                        context.Connection.RemoteIpAddress = remoteIp;
                    }

                    return nextMiddleware();
                });

                next(app);
            };
        }
    }
}
