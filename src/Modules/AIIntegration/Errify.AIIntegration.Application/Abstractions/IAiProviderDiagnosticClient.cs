using Errify.AIIntegration.Application.Models;

namespace Errify.AIIntegration.Application.Abstractions;

public interface IAiProviderDiagnosticClient
{
    Task<AiConnectionTestResultDto> TestConnectionAsync(
        string provider,
        string baseUrl,
        string apiKey,
        string model,
        CancellationToken cancellationToken = default);

    Task<AiProviderModelsResultDto> ListModelsAsync(
        string provider,
        string baseUrl,
        string apiKey,
        CancellationToken cancellationToken = default);

    Task<AiPlaygroundResultDto> RunPlaygroundAsync(
        string provider,
        string baseUrl,
        string apiKey,
        string model,
        string? systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default);

    Task<AiTtsTestResultDto> TestTtsAsync(
        bool useRealAi,
        string provider,
        string baseUrl,
        string apiKey,
        string ttsModel,
        string voice,
        string text,
        CancellationToken cancellationToken = default);
}
