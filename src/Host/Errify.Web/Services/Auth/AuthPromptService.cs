namespace Errify.Web.Services.Auth;

public enum AuthPromptTab
{
    Login = 0,
    Register = 1
}

public sealed record AuthPromptRequest(
    string? ReasonMessage,
    AuthPromptTab DefaultTab = AuthPromptTab.Login,
    string? ReturnUrl = null);

public interface IAuthPromptService
{
    bool IsOpen { get; }

    AuthPromptRequest? CurrentRequest { get; }

    event Action? OnChanged;

    void Show(string? reasonMessage = null, AuthPromptTab defaultTab = AuthPromptTab.Login, string? returnUrl = null);

    void Close();
}

public sealed class AuthPromptService : IAuthPromptService
{
    public bool IsOpen { get; private set; }

    public AuthPromptRequest? CurrentRequest { get; private set; }

    public event Action? OnChanged;

    public void Show(string? reasonMessage = null, AuthPromptTab defaultTab = AuthPromptTab.Login, string? returnUrl = null)
    {
        CurrentRequest = new AuthPromptRequest(reasonMessage, defaultTab, returnUrl);
        IsOpen = true;
        OnChanged?.Invoke();
    }

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        CurrentRequest = null;
        OnChanged?.Invoke();
    }
}
