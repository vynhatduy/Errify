using System.Net;
using System.Net.Http.Json;
using Errify.Identity.Application;
using Errify.Identity.Application.Commands.Login;
using Errify.Identity.Application.Commands.Register;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
                    services.RemoveAll<IDispatcher>();
                    services.AddSingleton(mockDispatcher);
                });
            });
    }
}
