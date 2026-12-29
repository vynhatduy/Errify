using Errify.Web.Services.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;

namespace Errify.Web.Services.Audio;

public static class BffAudioEndpoints
{
    public const string BackendHttpClientName = "ErrifyBffAudioBackend";

    public static IEndpointRouteBuilder MapBffAudioEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/bff/audio")
            .AllowAnonymous();

        group.MapGet("/tts", ProxyTtsAsync);
        group.MapGet("/dictation/{itemId:guid}", ProxyDictationAudioAsync);

        return endpoints;
    }

    private static async Task<IResult> ProxyTtsAsync(
        [FromQuery] string? text,
        [FromQuery] string? voice,
        IHttpClientFactory httpClientFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        HttpClient client = httpClientFactory.CreateClient(BackendHttpClientName);

        string query = $"?text={Uri.EscapeDataString(text ?? string.Empty)}";
        if (!string.IsNullOrWhiteSpace(voice))
        {
            query += $"&voice={Uri.EscapeDataString(voice)}";
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/audio/tts{query}");
        BffAuthEndpoints.AttachIncomingAuthCookies(request, httpContext);
        BffAuthEndpoints.AttachClientMetadataHeaders(request, httpContext);

        if (httpContext.Request.Headers.TryGetValue("If-None-Match", out StringValues ifNoneMatch) &&
            !StringValues.IsNullOrEmpty(ifNoneMatch))
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", ifNoneMatch.ToArray());
        }

        using HttpResponseMessage response = await client
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (response.Headers.ETag is not null)
        {
            httpContext.Response.Headers.ETag = response.Headers.ETag.ToString();
        }

        if (response.Headers.CacheControl is not null)
        {
            httpContext.Response.Headers.CacheControl = response.Headers.CacheControl.ToString();
        }

        if (response.StatusCode == System.Net.HttpStatusCode.NotModified)
        {
            return Results.StatusCode(StatusCodes.Status304NotModified);
        }

        if (!response.IsSuccessStatusCode)
        {
            string rawError = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            string errorContentType = response.Content.Headers.ContentType?.MediaType ?? "application/problem+json";
            return Results.Content(rawError, errorContentType, statusCode: (int)response.StatusCode);
        }

        byte[] audioBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        string contentType = response.Content.Headers.ContentType?.MediaType ?? "audio/mpeg";
        return Results.Bytes(audioBytes, contentType, enableRangeProcessing: true);
    }

    private static async Task<IResult> ProxyDictationAudioAsync(
        Guid itemId,
        IHttpClientFactory httpClientFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        HttpClient client = httpClientFactory.CreateClient(BackendHttpClientName);

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/dictation/items/{itemId}/audio");
        BffAuthEndpoints.AttachIncomingAuthCookies(request, httpContext);
        BffAuthEndpoints.AttachClientMetadataHeaders(request, httpContext);

        if (httpContext.Request.Headers.TryGetValue("Range", out StringValues range) &&
            !StringValues.IsNullOrEmpty(range))
        {
            request.Headers.TryAddWithoutValidation("Range", range.ToArray());
        }

        using HttpResponseMessage response = await client
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            string rawError = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            string errorContentType = response.Content.Headers.ContentType?.MediaType ?? "application/problem+json";
            return Results.Content(rawError, errorContentType, statusCode: (int)response.StatusCode);
        }

        if (response.Content.Headers.ContentRange is not null)
        {
            httpContext.Response.Headers.ContentRange = response.Content.Headers.ContentRange.ToString();
        }

        if (response.Headers.AcceptRanges.Count > 0)
        {
            httpContext.Response.Headers.AcceptRanges = string.Join(", ", response.Headers.AcceptRanges);
        }

        httpContext.Response.StatusCode = (int)response.StatusCode;
        httpContext.Response.ContentType = response.Content.Headers.ContentType?.MediaType ?? "audio/mpeg";
        if (response.Content.Headers.ContentLength is long contentLength)
        {
            httpContext.Response.ContentLength = contentLength;
        }

        await using Stream responseStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await responseStream.CopyToAsync(httpContext.Response.Body, cancellationToken).ConfigureAwait(false);
        return Results.Empty;
    }
}
