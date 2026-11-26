using System.Net;
using System.Text.Json;
using Errify.Api.Infrastructure;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Results;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Errify.Tests.Unit.Api;

[Trait("Category", "Unit")]
public sealed class GlobalExceptionHandlerTests : IDisposable
{
    private readonly ServiceProvider _serviceProvider;

    public GlobalExceptionHandlerTests()
    {
        _serviceProvider = new ServiceCollection()
            .AddLogging()
            .AddProblemDetails()
            .BuildServiceProvider();
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
    }

    [Fact]
    public async Task DomainException_MapsTo422ProblemDetails()
    {
        var handler = CreateHandler();
        var httpContext = CreateHttpContext("/api/attempts", correlationIdHeader: "corr-domain-422");
        var exception = new DomainException(new Error("Attempt.AlreadySubmitted", "This attempt has already been submitted."));

        bool handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        httpContext.Response.ContentType.Should().StartWith("application/problem+json");

        using JsonDocument json = await ReadResponseJsonAsync(httpContext.Response);
        JsonElement root = json.RootElement;

        root.GetProperty("status").GetInt32().Should().Be(422);
        root.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace();
        root.GetProperty("detail").GetString().Should().Be("This attempt has already been submitted.");
        root.GetProperty("errorCode").GetString().Should().Be("Attempt.AlreadySubmitted");
        root.GetProperty("correlationId").GetString().Should().Be("corr-domain-422");
    }

    [Fact]
    public async Task ConcurrencyConflictException_MapsTo409ProblemDetails()
    {
        var handler = CreateHandler();
        var httpContext = CreateHttpContext("/api/auth/refresh", correlationIdHeader: "corr-conflict-409");
        var exception = new ConcurrencyConflictException("Concurrent update conflict.");

        bool handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        httpContext.Response.ContentType.Should().StartWith("application/problem+json");

        using JsonDocument json = await ReadResponseJsonAsync(httpContext.Response);
        JsonElement root = json.RootElement;

        root.GetProperty("status").GetInt32().Should().Be(409);
        root.GetProperty("errorCode").GetString().Should().Be("Concurrency.Conflict");
        root.GetProperty("correlationId").GetString().Should().Be("corr-conflict-409");
    }

    [Fact]
    public async Task UnhandledException_MapsTo500ProblemDetails_AndHidesSensitiveDetails()
    {
        var handler = CreateHandler();
        var httpContext = CreateHttpContext("/api/sessions", correlationIdHeader: null, traceIdentifier: "trace-fallback-500");
        const string sensitiveMessage = "Database password=SuperSecretPassword123 failed on internal host 10.0.0.99";
        var exception = new InvalidOperationException(
            sensitiveMessage,
            new Exception("Inner secret SQL detail"));

        bool handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        httpContext.Response.ContentType.Should().StartWith("application/problem+json");

        string rawBody = await ReadResponseBodyAsync(httpContext.Response);
        rawBody.Should().NotContain(sensitiveMessage);
        rawBody.Should().NotContain("Inner secret SQL detail");
        rawBody.Should().NotContain("InvalidOperationException");
        rawBody.Should().NotContain("StackTrace");

        using JsonDocument json = JsonDocument.Parse(rawBody);
        JsonElement root = json.RootElement;

        root.GetProperty("status").GetInt32().Should().Be(500);
        root.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace();
        root.GetProperty("detail").GetString().Should().NotBeNullOrWhiteSpace();
        root.GetProperty("correlationId").GetString().Should().Be("trace-fallback-500");
    }

    [Fact]
    public async Task CorrelationId_WhenHeaderIsWhitespace_ShouldFallbackToTraceIdentifier()
    {
        var handler = CreateHandler();
        var httpContext = CreateHttpContext("/api/items", correlationIdHeader: "   ", traceIdentifier: "trace-xyz");
        var exception = new DomainException(new Error("Item.Invalid", "Invalid item."));

        await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        using JsonDocument json = await ReadResponseJsonAsync(httpContext.Response);
        json.RootElement.GetProperty("correlationId").GetString().Should().Be("trace-xyz");
    }

    [Fact]
    public async Task ApiPipeline_WhenEndpointThrowsDomainException_ShouldReturn422ProblemDetails()
    {
        using var factory = CreateFactoryWithExceptionEndpoints();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/_test/domain-exception");
        request.Headers.Add("X-Correlation-Id", "pipeline-corr-422");

        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument json = JsonDocument.Parse(body);
        JsonElement root = json.RootElement;

        root.GetProperty("status").GetInt32().Should().Be(422);
        root.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace();
        root.GetProperty("errorCode").GetString().Should().Be("Session.LimitReached");
        root.GetProperty("detail").GetString().Should().Be("Maximum active sessions reached.");
        root.GetProperty("correlationId").GetString().Should().Be("pipeline-corr-422");
    }

    [Fact]
    public async Task ApiPipeline_WhenEndpointThrowsUnhandledException_ShouldReturn500WithoutStackTrace()
    {
        using var factory = CreateFactoryWithExceptionEndpoints();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/_test/unhandled-exception");
        request.Headers.Add("X-Correlation-Id", "pipeline-corr-500");

        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        string body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain("TOP_SECRET_CONNECTION_STRING");
        body.Should().NotContain("ExceptionEndpointStartupFilter");

        using JsonDocument json = JsonDocument.Parse(body);
        JsonElement root = json.RootElement;

        root.GetProperty("status").GetInt32().Should().Be(500);
        root.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace();
        root.GetProperty("detail").GetString().Should().NotBeNullOrWhiteSpace();
        root.GetProperty("correlationId").GetString().Should().Be("pipeline-corr-500");
    }

    private GlobalExceptionHandler CreateHandler()
    {
        IProblemDetailsService problemDetailsService = _serviceProvider.GetRequiredService<IProblemDetailsService>();
        return new GlobalExceptionHandler(problemDetailsService, NullLogger<GlobalExceptionHandler>.Instance);
    }

    private static DefaultHttpContext CreateHttpContext(
        string path,
        string? correlationIdHeader,
        string traceIdentifier = "default-trace-id")
    {
        var context = new DefaultHttpContext
        {
            TraceIdentifier = traceIdentifier
        };
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();

        if (correlationIdHeader is not null)
        {
            context.Request.Headers["X-Correlation-Id"] = correlationIdHeader;
        }

        return context;
    }

    private static async Task<string> ReadResponseBodyAsync(HttpResponse response)
    {
        response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(response.Body, leaveOpen: true);
        return await reader.ReadToEndAsync();
    }

    private static async Task<JsonDocument> ReadResponseJsonAsync(HttpResponse response)
    {
        string body = await ReadResponseBodyAsync(response);
        return JsonDocument.Parse(body);
    }

    private static WebApplicationFactory<Program> CreateFactoryWithExceptionEndpoints()
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    services.AddSingleton<IStartupFilter, ExceptionEndpointStartupFilter>();
                });
            });
    }

    private sealed class ExceptionEndpointStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                next(app);

                app.Map("/_test/domain-exception", branch =>
                {
                    branch.Run(_ => throw new DomainException(
                        new Error("Session.LimitReached", "Maximum active sessions reached.")));
                });

                app.Map("/_test/unhandled-exception", branch =>
                {
                    branch.Run(_ => throw new InvalidOperationException("TOP_SECRET_CONNECTION_STRING"));
                });
            };
        }
    }
}
