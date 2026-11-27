using System.Security.Claims;
using Microsoft.Extensions.Options;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace Errify.Api.Infrastructure.Observability;

internal static class ObservabilityExtensions
{
    private const string DevelopmentConsoleTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] [{CorrelationId}] [{UserId}] {Message:lj}{NewLine}{Exception}";

    public static WebApplicationBuilder AddErrifyObservability(this WebApplicationBuilder builder)
    {
        IConfigurationSection section = builder.Configuration.GetSection(ObservabilityOptions.SectionName);
        builder.Services.Configure<ObservabilityOptions>(section);

        ObservabilityOptions options = section.Get<ObservabilityOptions>() ?? new ObservabilityOptions();

        builder.Host.UseSerilog((context, services, loggerConfiguration) =>
        {
            ObservabilityOptions runtimeOptions = context.Configuration
                .GetSection(ObservabilityOptions.SectionName)
                .Get<ObservabilityOptions>() ?? options;

            loggerConfiguration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Enrich.WithMachineName()
                .Enrich.WithProperty("ServiceName", runtimeOptions.ServiceName)
                .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName);

            if (context.HostingEnvironment.IsDevelopment())
            {
                loggerConfiguration.WriteTo.Console(outputTemplate: DevelopmentConsoleTemplate);
            }
            else
            {
                loggerConfiguration.WriteTo.Console(new RenderedCompactJsonFormatter());
            }

            if (!string.IsNullOrWhiteSpace(runtimeOptions.SeqServerUrl))
            {
                loggerConfiguration.WriteTo.Seq(
                    runtimeOptions.SeqServerUrl,
                    apiKey: string.IsNullOrWhiteSpace(runtimeOptions.SeqApiKey)
                        ? null
                        : runtimeOptions.SeqApiKey);
            }
        });

        string serviceVersion = typeof(Program).Assembly.GetName().Version?.ToString() ?? "1.0.0";

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(
                serviceName: options.ServiceName,
                serviceVersion: serviceVersion))
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(options.ServiceName)
                    .AddSource("Microsoft.AspNetCore.SignalR.Server")
                    .AddAspNetCoreInstrumentation(aspNetCore =>
                    {
                        aspNetCore.RecordException = true;
                        aspNetCore.Filter = static httpContext =>
                            !httpContext.Request.Path.StartsWithSegments("/metrics", StringComparison.OrdinalIgnoreCase);
                    })
                    .AddHttpClientInstrumentation(http =>
                    {
                        http.RecordException = true;
                    })
                    .AddEntityFrameworkCoreInstrumentation(ef =>
                    {
                        ef.SetDbStatementForText = true;
                    });

                if (!string.IsNullOrWhiteSpace(options.OtlpTracesEndpoint))
                {
                    tracing.AddOtlpExporter(otlp =>
                    {
                        otlp.Endpoint = new Uri(options.OtlpTracesEndpoint);
                        otlp.Protocol = OtlpExportProtocol.HttpProtobuf;
                    });
                }
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddMeter(options.ServiceName)
                    .AddMeter("Microsoft.AspNetCore.Hosting")
                    .AddMeter("Microsoft.AspNetCore.Server.Kestrel")
                    .AddMeter("Microsoft.AspNetCore.Http.Connections")
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddPrometheusExporter();
            });

        return builder;
    }

    public static WebApplication UseErrifyObservability(this WebApplication app)
    {
        app.UseSerilogRequestLogging(options =>
        {
            options.GetLevel = static (httpContext, _, ex) =>
            {
                if (ex is not null || httpContext.Response.StatusCode >= StatusCodes.Status500InternalServerError)
                {
                    return LogEventLevel.Error;
                }

                if (httpContext.Request.Path.StartsWithSegments("/metrics", StringComparison.OrdinalIgnoreCase))
                {
                    return LogEventLevel.Verbose;
                }

                return LogEventLevel.Information;
            };

            options.EnrichDiagnosticContext = static (diagnosticContext, httpContext) =>
            {
                string correlationId = CorrelationIdResolver.Resolve(httpContext);
                string userId = httpContext.User.FindFirst("sub")?.Value
                    ?? httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? "anonymous";

                diagnosticContext.Set("CorrelationId", correlationId);
                diagnosticContext.Set("UserId", userId);
                diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value);
                diagnosticContext.Set("RequestScheme", httpContext.Request.Scheme);
            };
        });

        return app;
    }

    public static WebApplication MapErrifyObservabilityEndpoints(this WebApplication app)
    {
        ObservabilityOptions options = app.Services.GetRequiredService<IOptions<ObservabilityOptions>>().Value;

        if (options.EnablePrometheusEndpoint)
        {
            app.UseOpenTelemetryPrometheusScrapingEndpoint();
        }

        return app;
    }
}
