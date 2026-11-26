namespace Errify.Web.Models;

public sealed record TranscribedSpeechViewModel(
    string Text,
    string Language);

public sealed record RecordedAudioPayload(
    byte[] Data,
    string MimeType,
    string FileName);
