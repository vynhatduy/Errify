namespace Errify.AIIntegration.Application.Audio;

public sealed class AiAudioSynthesisException : Exception
{
    public AiAudioSynthesisException(string message, int? statusCode = null, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }

    public int? StatusCode { get; }
}
