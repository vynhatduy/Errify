using System.Security.Claims;
using Errify.AIIntegration.Application.Abstractions;
using Errify.Api.Infrastructure.Auth;

namespace Errify.Api.Infrastructure;

/// <summary>Điền thông tin người gọi vào <see cref="IAiCallContext"/> để lớp đo đếm AI biết ai đang gọi.</summary>
internal sealed class AiCallContextMiddleware
{
    private readonly RequestDelegate _next;

    public AiCallContextMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context)
    {
        IAiCallContext? aiContext = context.RequestServices.GetService<IAiCallContext>();
        if (aiContext is not null)
        {
            ClaimsPrincipal user = context.User;
            Guid? userId = user.TryGetUserId(out Guid parsed) ? parsed : null;
            aiContext.Set(userId, user.IsInRole("Admin"));
        }

        return _next(context);
    }
}
