using Errify.SharedKernel.Domain;

namespace Errify.Dictation.Domain.Entities;

public sealed class DictationItem : Entity
{
    private DictationItem()
    {
    }

    private DictationItem(
        Guid id,
        Guid packId,
        int orderIndex,
        string title,
        string transcript,
        string audioFileName,
        string audioStorageKey,
        string contentType,
        long audioSizeBytes)
        : base(id)
    {
        PackId = packId;
        OrderIndex = orderIndex;
        Title = title;
        Transcript = transcript;
        AudioFileName = audioFileName;
        AudioStorageKey = audioStorageKey;
        ContentType = contentType;
        AudioSizeBytes = audioSizeBytes;
    }

    public Guid PackId { get; private set; }

    public int OrderIndex { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Transcript { get; private set; } = string.Empty;

    public string AudioFileName { get; private set; } = string.Empty;

    public string AudioStorageKey { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = "audio/mpeg";

    public long AudioSizeBytes { get; private set; }

    public static DictationItem Create(
        Guid packId,
        int orderIndex,
        string title,
        string transcript,
        string audioFileName,
        string audioStorageKey,
        string contentType,
        long audioSizeBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(transcript);
        ArgumentException.ThrowIfNullOrWhiteSpace(audioFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(audioStorageKey);

        return new DictationItem(
            Guid.NewGuid(),
            packId,
            orderIndex,
            title.Trim(),
            transcript.Trim(),
            audioFileName.Trim(),
            audioStorageKey.Trim(),
            string.IsNullOrWhiteSpace(contentType) ? "audio/mpeg" : contentType.Trim(),
            audioSizeBytes);
    }
}
