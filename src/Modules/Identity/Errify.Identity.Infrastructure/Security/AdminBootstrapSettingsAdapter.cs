using Errify.Identity.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Errify.Identity.Infrastructure.Security;

internal sealed class AdminBootstrapSettingsAdapter : IAdminBootstrapSettings
{
    private readonly IOptionsMonitor<AdminBootstrapOptions> _options;

    public AdminBootstrapSettingsAdapter(IOptionsMonitor<AdminBootstrapOptions> options)
    {
        _options = options;
    }

    public bool AutoPromoteFirstUser => _options.CurrentValue.AutoPromoteFirstUser;
}
