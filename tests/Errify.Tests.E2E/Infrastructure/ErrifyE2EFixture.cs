using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Playwright;

namespace Errify.Tests.E2E.Infrastructure;

public sealed class ErrifyE2EFixture : IAsyncLifetime
{
    private const string DevJwtSigningKey = "errify-local-development-signing-key-minimum-32-bytes";
    private const string DevJwtIssuer = "Errify.Dev";
    private const string DevJwtAudience = "Errify.Clients";

    private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(15) };
    private IPlaywright? _playwright;

    public string WebBaseUrl { get; } =
        Environment.GetEnvironmentVariable("ERRIFY_WEB_URL")?.TrimEnd('/') ?? "http://localhost:5001";

    public string ApiBaseUrl { get; } =
        Environment.GetEnvironmentVariable("ERRIFY_API_URL")?.TrimEnd('/') ?? "http://localhost:5000";

    public string ArtifactsDirectory { get; } =
        Environment.GetEnvironmentVariable("ERRIFY_E2E_ARTIFACTS_DIR")
        ?? Path.Combine(AppContext.BaseDirectory, "e2e-artifacts");

    public IBrowser Browser { get; private set; } = default!;

    public IReadOnlyDictionary<string, QuestionChoiceExpectation> SeededQuestions { get; } =
        new Dictionary<string, QuestionChoiceExpectation>(StringComparer.Ordinal)
        {
            ["[E2E-C2-01] Neither the committee nor the chairperson ___ willing to compromise yesterday."] =
                new("were", "was"),
            ["[E2E-C2-02] Scarcely ___ she arrived at the terminal when the flight departed."] =
                new("did", "had"),
            ["[E2E-C2-03] Had the board acted sooner, the fiscal crisis ___ averted."] =
                new("would be", "would have been"),
            ["[E2E-C2-04] The CEO insisted that the auditor ___ every ledger entry carefully."] =
                new("reviews", "review"),
            ["[E2E-C2-05] Seldom ___ such meticulous attention to syntactic nuance in modern prose."] =
                new("we encounter", "do we encounter")
        };

    public async Task InitializeAsync()
    {
        await EnsureServicesHealthyAsync();
        await SeedDeterministicC2QuestionsAsync();

        _playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true,
            Args =
            [
                "--use-fake-device-for-media-stream",
                "--use-fake-ui-for-media-stream"
            ]
        });
    }

    public async Task<IBrowserContext> CreateContextAsync(string? recordVideoDir = null)
    {
        BrowserNewContextOptions options = new()
        {
            BaseURL = WebBaseUrl,
            Permissions = ["microphone"],
            ViewportSize = new ViewportSize { Width = 1280, Height = 900 }
        };

        if (!string.IsNullOrWhiteSpace(recordVideoDir))
        {
            Directory.CreateDirectory(recordVideoDir);
            options.RecordVideoDir = recordVideoDir;
            options.RecordVideoSize = new RecordVideoSize { Width = 1280, Height = 900 };
        }

        IBrowserContext context = await Browser.NewContextAsync(options);

        context.SetDefaultTimeout(15_000);
        return context;
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.CloseAsync();
        }

        _playwright?.Dispose();
        _httpClient.Dispose();
    }

    private async Task EnsureServicesHealthyAsync()
    {
        using HttpResponseMessage apiHealth = await _httpClient.GetAsync($"{ApiBaseUrl}/health");
        if (apiHealth.StatusCode != HttpStatusCode.OK)
        {
            throw new InvalidOperationException(
                $"Errify API health endpoint at {ApiBaseUrl}/health returned {(int)apiHealth.StatusCode}.");
        }

        using HttpResponseMessage webHome = await _httpClient.GetAsync(WebBaseUrl);
        if (webHome.StatusCode != HttpStatusCode.OK)
        {
            throw new InvalidOperationException(
                $"Errify Web endpoint at {WebBaseUrl} returned {(int)webHome.StatusCode}.");
        }
    }

    private async Task SeedDeterministicC2QuestionsAsync()
    {
        string adminToken = BuildDevAdminJwt();
        var questions = new object[]
        {
            BuildSeedQuestion("e2e-c2-01", "[E2E-C2-01] Neither the committee nor the chairperson ___ willing to compromise yesterday.", "was", "were", "are", "be", "Cấu trúc Neither A nor B chia động từ theo chủ ngữ gần nhất ('the chairperson' - số ít, quá khứ đơn)."),
            BuildSeedQuestion("e2e-c2-02", "[E2E-C2-02] Scarcely ___ she arrived at the terminal when the flight departed.", "had", "did", "was", "has", "Đảo ngữ 'Scarcely + had + S + V3 ... when ...' diễn tả hành động vừa xảy ra trước quá khứ."),
            BuildSeedQuestion("e2e-c2-03", "[E2E-C2-03] Had the board acted sooner, the fiscal crisis ___ averted.", "would have been", "would be", "will be", "had been", "Đảo ngữ câu điều kiện loại 3 bị động dùng 'would have been + V3'."),
            BuildSeedQuestion("e2e-c2-04", "[E2E-C2-04] The CEO insisted that the auditor ___ every ledger entry carefully.", "review", "reviews", "reviewed", "reviewing", "Thức giả định (Subjunctive) sau 'insisted that' dùng động từ nguyên thể không 'to' ('review')."),
            BuildSeedQuestion("e2e-c2-05", "[E2E-C2-05] Seldom ___ such meticulous attention to syntactic nuance in modern prose.", "do we encounter", "we encounter", "we encountered", "encountering", "Đảo ngữ với trạng từ phủ định 'Seldom' ở đầu câu phải đảo trợ động từ 'do' lên trước chủ ngữ.")
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{ApiBaseUrl}/api/v1/admin/questions/import");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        request.Content = JsonContent.Create(new { questions });

        using HttpResponseMessage response = await _httpClient.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            string body = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"Failed to seed E2E C2 questions ({(int)response.StatusCode}): {body}");
        }
    }

    private static object BuildSeedQuestion(
        string externalKey,
        string content,
        string correct,
        string wrong1,
        string wrong2,
        string wrong3,
        string explanationVi)
    {
        return new
        {
            externalKey,
            content,
            contentLevel = "C2",
            explanationVi,
            errorPatternCodes = new[] { "THIRD_PERSON_S_MISSING" },
            answerOptions = new[]
            {
                new { text = correct, isCorrect = true },
                new { text = wrong1, isCorrect = false },
                new { text = wrong2, isCorrect = false },
                new { text = wrong3, isCorrect = false }
            }
        };
    }

    private static string BuildDevAdminJwt()
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string headerJson = JsonSerializer.Serialize(new { alg = "HS256", typ = "JWT" });
        string payloadJson = JsonSerializer.Serialize(new
        {
            sub = "00000000-0000-0000-0000-000000000001",
            jti = Guid.NewGuid().ToString(),
            role = "Admin",
            iss = DevJwtIssuer,
            aud = DevJwtAudience,
            nbf = now - 60,
            iat = now - 60,
            exp = now + 600
        });

        string headerEncoded = Base64UrlEncode(Encoding.UTF8.GetBytes(headerJson));
        string payloadEncoded = Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
        string signingInput = $"{headerEncoded}.{payloadEncoded}";

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(DevJwtSigningKey));
        byte[] signatureBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(signingInput));
        return $"{signingInput}.{Base64UrlEncode(signatureBytes)}";
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public sealed record QuestionChoiceExpectation(string WrongOptionText, string CorrectOptionText);
}
