namespace Errify.Api.Infrastructure.Observability;

internal sealed class ObservabilityOptions
{
    public const string SectionName = "Observability";

    public string ServiceName { get; init; } = "Errify.Api";

    public string? SeqServerUrl { get; init; }

    public string? SeqApiKey { get; init; }

    public string? OtlpTracesEndpoint { get; init; }

    public bool EnablePrometheusEndpoint { get; init; } = true;
}
