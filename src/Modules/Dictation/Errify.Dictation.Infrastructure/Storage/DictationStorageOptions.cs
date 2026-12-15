namespace Errify.Dictation.Infrastructure.Storage;

public sealed class DictationStorageOptions
{
    public const string SectionName = "DictationStorage";

    public string RootPath { get; set; } = Path.Combine(
        AppContext.BaseDirectory,
        "App_Data",
        "dictation-audio");

    public string? SeedZipPath { get; set; }
}
