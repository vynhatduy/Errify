using System.IO.Compression;
using System.Text;
using Errify.Dictation.Application.Services;
using Errify.SharedKernel.Results;
using FluentAssertions;

namespace Errify.Tests.Unit.Dictation;

[Trait("Category", "Unit")]
public sealed class ZipDictationPackParserTests
{
    [Fact]
    public void Parse_SampleZip_ShouldParseAllEntriesSuccessfully()
    {
        byte[] zipBytes = ZipDictationPackParser.BuildSampleZipBytes();
        using var ms = new MemoryStream(zipBytes);

        Result<ParsedDictationPack> result = ZipDictationPackParser.Parse(ms);

        result.IsSuccess.Should().BeTrue();
        result.Value.SuggestedTitle.Should().Be("Daily Conversation Pack 01");
        result.Value.SuggestedLevel.Should().Be("B1");
        result.Value.Entries.Should().HaveCount(2);
        result.Value.Entries[0].Transcript.Should().Contain("reserve a table");
        result.Value.Entries[0].ContentType.Should().Be("audio/mpeg");
    }

    [Fact]
    public void Parse_PairedAudioAndTxtFilesWithoutManifest_ShouldPairByStem()
    {
        byte[] zipBytes = BuildZip(archive =>
        {
            WriteBytes(archive, "lesson/01.mp3", [0xFF, 0xFB, 0x90, 0x00]);
            WriteText(archive, "lesson/01.txt", "Practice makes progress.");
            WriteBytes(archive, "lesson/02.wav", [0x52, 0x49, 0x46, 0x46]);
            WriteText(archive, "lesson/02.txt", "Listen carefully and type.");
        });

        using var ms = new MemoryStream(zipBytes);
        Result<ParsedDictationPack> result = ZipDictationPackParser.Parse(ms);

        result.IsSuccess.Should().BeTrue();
        result.Value.Entries.Should().HaveCount(2);
        result.Value.Entries[0].AudioFileName.Should().Be("01.mp3");
        result.Value.Entries[0].Transcript.Should().Be("Practice makes progress.");
        result.Value.Entries[1].ContentType.Should().Be("audio/wav");
        result.Value.Entries[1].Transcript.Should().Be("Listen carefully and type.");
    }

    [Fact]
    public void Parse_CsvManifest_ShouldParseCorrectly()
    {
        byte[] zipBytes = BuildZip(archive =>
        {
            WriteText(archive, "answers.csv",
                "audioFile,answerText,title\n01.mp3,\"Hello, world!\",Greeting\n");
            WriteBytes(archive, "01.mp3", [0xFF, 0xFB, 0x90, 0x00]);
        });

        using var ms = new MemoryStream(zipBytes);
        Result<ParsedDictationPack> result = ZipDictationPackParser.Parse(ms);

        result.IsSuccess.Should().BeTrue();
        result.Value.Entries.Should().ContainSingle();
        result.Value.Entries[0].Title.Should().Be("Greeting");
        result.Value.Entries[0].Transcript.Should().Be("Hello, world!");
    }

    [Fact]
    public void Parse_ZipWithPathTraversalEntry_ShouldFailValidation()
    {
        byte[] zipBytes = BuildZip(archive =>
        {
            WriteText(archive, "../evil.txt", "bad");
        });

        using var ms = new MemoryStream(zipBytes);
        Result<ParsedDictationPack> result = ZipDictationPackParser.Parse(ms);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Dictation.InvalidZipFormat");
    }

    private static byte[] BuildZip(Action<ZipArchive> populate)
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            populate(archive);
        }
        return ms.ToArray();
    }

    private static void WriteText(ZipArchive archive, string path, string text)
    {
        ZipArchiveEntry entry = archive.CreateEntry(path);
        using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
        writer.Write(text);
    }

    private static void WriteBytes(ZipArchive archive, string path, byte[] bytes)
    {
        ZipArchiveEntry entry = archive.CreateEntry(path);
        using Stream stream = entry.Open();
        stream.Write(bytes, 0, bytes.Length);
    }
}
