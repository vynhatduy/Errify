using System.Text.Json.Serialization;

namespace Errify.Web.Models;

public sealed class ApiProblemDetails
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("status")]
    public int? Status { get; set; }

    [JsonPropertyName("detail")]
    public string? Detail { get; set; }

    [JsonPropertyName("instance")]
    public string? Instance { get; set; }

    [JsonPropertyName("errorCode")]
    public string? ErrorCode { get; set; }

    [JsonPropertyName("correlationId")]
    public string? CorrelationId { get; set; }

    [JsonPropertyName("errors")]
    public Dictionary<string, string[]>? Errors { get; set; }
}

public sealed record ApiResult(
    bool IsSuccess,
    int StatusCode,
    ApiProblemDetails? Problem)
{
    public static ApiResult Success(int statusCode = 200) => new(true, statusCode, null);

    public static ApiResult Failure(int statusCode, ApiProblemDetails problem) => new(false, statusCode, problem);
}

public sealed record ApiResult<T>(
    bool IsSuccess,
    T? Value,
    int StatusCode,
    ApiProblemDetails? Problem)
{
    public static ApiResult<T> Success(T value, int statusCode = 200) => new(true, value, statusCode, null);

    public static ApiResult<T> Failure(int statusCode, ApiProblemDetails problem) => new(false, default, statusCode, problem);
}
