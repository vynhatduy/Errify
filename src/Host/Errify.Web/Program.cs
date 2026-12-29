using Errify.Web.Components;
using Errify.Web.Models;
using Errify.Web.Services.Analytics;
using Errify.Web.Services.Api;
using Errify.Web.Services.Audio;
using Errify.Web.Services.Auth;
using Errify.Web.Services.Notifications;
using Errify.Web.Services.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddAuthentication(WebHostCookieAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, WebHostCookieAuthenticationHandler>(
        WebHostCookieAuthenticationHandler.SchemeName,
        static _ => { });
builder.Services.AddAuthorization();
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ServerSideCookieBridge>(_ => new ServerSideCookieBridge());
builder.Services.AddSingleton<IWebHostTokenVerifier, BackendWebHostTokenVerifier>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 2;
    options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("10.0.0.0"), 8));
    options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("100.64.0.0"), 10));
    options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("172.16.0.0"), 12));
    options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("192.168.0.0"), 16));
});

R2DataProtectionOptions r2DataProtection = R2DataProtectionOptions.FromConfiguration(builder.Configuration);
string? dataProtectionKeysDir = builder.Configuration["DataProtection:KeysDirectory"];
if (r2DataProtection.HasAnyValue && !r2DataProtection.IsConfigured)
{
    string missing = string.Join(", ", r2DataProtection.GetMissingRequiredFields());
    throw new InvalidOperationException(
        $"Incomplete Cloudflare R2 DataProtection configuration. Missing required settings: {missing}.");
}

if (r2DataProtection.IsConfigured)
{
    builder.Services.AddSingleton(Options.Create(r2DataProtection));
    builder.Services.AddDataProtection()
        .SetApplicationName("Errify.Web");
    builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
        new ConfigureOptions<KeyManagementOptions>(options =>
        {
            IOptions<R2DataProtectionOptions> r2Options = sp.GetRequiredService<IOptions<R2DataProtectionOptions>>();
            ILogger<R2XmlRepository> logger = sp.GetRequiredService<ILogger<R2XmlRepository>>();
            options.XmlRepository = new R2XmlRepository(
                R2XmlRepository.CreateS3Client(r2Options.Value),
                r2Options,
                logger);
        }));
}
else if (!string.IsNullOrWhiteSpace(dataProtectionKeysDir))
{
    Directory.CreateDirectory(dataProtectionKeysDir);
    builder.Services.AddDataProtection()
        .SetApplicationName("Errify.Web")
        .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysDir));
}

builder.Services.Configure<ApiSettings>(builder.Configuration.GetSection(ApiSettings.SectionName));

builder.Services.AddScoped<AuthCookieStore>();
builder.Services.AddScoped<IAuthPromptService, AuthPromptService>();
builder.Services.AddScoped<CookieAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(static sp =>
    sp.GetRequiredService<CookieAuthenticationStateProvider>());
builder.Services.AddScoped<INotificationHubClient, NotificationHubClient>();

// Share a single SocketsHttpHandler pool across circuits while isolating AuthCookieStore per Blazor circuit.
builder.Services.AddSingleton(static _ => new SocketsHttpHandler
{
    UseCookies = false,
    PooledConnectionLifetime = TimeSpan.FromMinutes(2)
});

builder.Services.AddHttpClient(BffAuthEndpoints.BackendHttpClientName, static (sp, client) =>
{
    ApiSettings apiSettings = sp.GetRequiredService<IOptions<ApiSettings>>().Value;
    client.BaseAddress = new Uri(apiSettings.BaseUrl, UriKind.Absolute);
    client.Timeout = TimeSpan.FromSeconds(15);
}).ConfigurePrimaryHttpMessageHandler(static () => new SocketsHttpHandler
{
    UseCookies = false,
    PooledConnectionLifetime = TimeSpan.FromMinutes(2)
});

builder.Services.AddHttpClient(BffAudioEndpoints.BackendHttpClientName, static (sp, client) =>
{
    ApiSettings apiSettings = sp.GetRequiredService<IOptions<ApiSettings>>().Value;
    client.BaseAddress = new Uri(apiSettings.BaseUrl, UriKind.Absolute);
    client.Timeout = TimeSpan.FromSeconds(30);
}).ConfigurePrimaryHttpMessageHandler(static () => new SocketsHttpHandler
{
    UseCookies = false,
    PooledConnectionLifetime = TimeSpan.FromMinutes(2)
});

builder.Services.AddScoped<IErrifyApiClient>(static sp =>
{
    AuthCookieStore cookieStore = sp.GetRequiredService<AuthCookieStore>();
    IHttpContextAccessor? httpContextAccessor = sp.GetService<IHttpContextAccessor>();
    SocketsHttpHandler sharedHandler = sp.GetRequiredService<SocketsHttpHandler>();
    ApiSettings apiSettings = sp.GetRequiredService<IOptions<ApiSettings>>().Value;

    var authHandler = new AuthCookieDelegatingHandler(cookieStore, httpContextAccessor, disposeInnerHandler: false)
    {
        InnerHandler = sharedHandler
    };

    var httpClient = new HttpClient(authHandler, disposeHandler: true)
    {
        BaseAddress = new Uri(apiSettings.BaseUrl, UriKind.Absolute),
        Timeout = TimeSpan.FromSeconds(120)
    };

    return new ErrifyApiClient(httpClient);
});

var app = builder.Build();

app.UseForwardedHeaders();
app.Use(static (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] = "microphone=(self), camera=(), geolocation=()";
    return next();
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = static ctx =>
    {
        string path = ctx.File.Name;
        if (path.EndsWith(".css", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "public, max-age=0, must-revalidate";
        }
    }
});
app.UseMiddleware<AuthSessionRefreshMiddleware>();
app.UseAuthentication();
app.UseMiddleware<VisitTrackingMiddleware>();
app.UseAuthorization();
app.UseAntiforgery();

app.MapBffAuthEndpoints();
app.MapBffAudioEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
