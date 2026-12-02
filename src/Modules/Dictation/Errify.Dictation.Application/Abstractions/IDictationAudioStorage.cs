namespace Errify.Dictation.Application.Abstractions;

public interface IDictationAudioStorage
{
    Task<string> SaveAsync(
        Guid packId,
        string fileName,
        byte[] audioBytes,
        CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default);

    Task DeletePackAsync(Guid packId, CancellationToken cancellationToken = default);
}
