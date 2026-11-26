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
builder.Services.AddScoped<AuthCookieDelegatingHandler>();
builder.Services.AddScoped<CookieAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(static sp =>
    sp.GetRequiredService<CookieAuthenticationStateProvider>());
builder.Services.AddScoped<INotificationHubClient, NotificationHubClient>();

builder.Services.AddHttpClient<IErrifyApiClient, ErrifyApiClient>((sp, client) =>
    {
        ApiSettings apiSettings = sp.GetRequiredService<IOptions<ApiSettings>>().Value;
        client.BaseAddress = new Uri(apiSettings.BaseUrl, UriKind.Absolute);
        client.Timeout = TimeSpan.FromSeconds(15);
    })
    .ConfigurePrimaryHttpMessageHandler(static () => new HttpClientHandler
    {
        UseCookies = false
    })
    .AddHttpMessageHandler<AuthCookieDelegatingHandler>();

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
