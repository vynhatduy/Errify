using System.Text.Json;
using Errify.Dictation.Application.Services;
using FluentAssertions;

namespace Errify.Tests.Unit.Dictation;

[Trait("Category", "Unit")]
public sealed class DictationSampleDatasetTests
{
    private sealed record SampleSeedEntry(
        int Order,
        string Title,
        string Gender,
        string Voice,
        string Level,
        string AnswerText);

    [Fact]
    public void Dictation100SamplesJson_ShouldHave100BalancedMaleAndFemaleEntries()
    {
        string? repoRoot = FindRepoRoot();
        if (repoRoot is null)
        {
            return;
        }

        string jsonPath = Path.Combine(repoRoot, "scripts", "dictation-100-samples.json");
        File.Exists(jsonPath).Should().BeTrue();

        List<SampleSeedEntry>? entries = JsonSerializer.Deserialize<List<SampleSeedEntry>>(
            File.ReadAllText(jsonPath),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        entries.Should().NotBeNull();
        ArgumentNullException.ThrowIfNull(entries);
        entries.Should().HaveCount(100);
        entries.Count(static e => e.Gender == "male").Should().Be(50);
        entries.Count(static e => e.Gender == "female").Should().Be(50);
        entries.Select(static e => e.Order).Should().BeEquivalentTo(Enumerable.Range(1, 100));
        entries.Should().OnlyContain(static e =>
            !string.IsNullOrWhiteSpace(e.Title) &&
            e.Title.Length <= 200 &&
            !string.IsNullOrWhiteSpace(e.AnswerText) &&
            e.AnswerText.Length <= 4000 &&
            !string.IsNullOrWhiteSpace(e.Voice));
    }

    [Fact]
    public void GeneratedZipPack_WhenPresent_ShouldParseCleanlyWith100AudioEntries()
    {
        string? repoRoot = FindRepoRoot();
        if (repoRoot is null)
        {
            return;
        }

        string zipPath = Path.Combine(repoRoot, "artifacts", "dictation-packs", "errify-dictation-100-samples.zip");
        if (!File.Exists(zipPath))
        {
            return;
        }

        using FileStream fs = File.OpenRead(zipPath);
        var result = ZipDictationPackParser.Parse(fs);

        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error.Message : string.Empty);
        result.Value.Entries.Should().HaveCount(100);
        result.Value.Entries.Should().OnlyContain(static e =>
            e.ContentType == "audio/mpeg" &&
            e.AudioBytes.Length > 512 &&
            !string.IsNullOrWhiteSpace(e.Transcript));
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Errify.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
