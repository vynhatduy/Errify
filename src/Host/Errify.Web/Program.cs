using Errify.Web.Components;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using Errify.Web.Services.Auth;
using Errify.Web.Services.Notifications;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddHttpContextAccessor();
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.Configure<ApiSettings>(builder.Configuration.GetSection(ApiSettings.SectionName));

builder.Services.AddScoped<AuthCookieStore>();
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
        Timeout = TimeSpan.FromSeconds(15)
    };

    return new ErrifyApiClient(httpClient);
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
