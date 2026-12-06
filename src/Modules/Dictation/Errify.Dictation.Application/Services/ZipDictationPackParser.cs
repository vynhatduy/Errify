using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Errify.SharedKernel.Results;

namespace Errify.Dictation.Application.Services;

public sealed record ParsedDictationEntry(
    int OrderIndex,
    string Title,
    string Transcript,
    string AudioFileName,
    string ContentType,
    byte[] AudioBytes);

public sealed record ParsedDictationPack(
    string? SuggestedTitle,
    string? SuggestedLevel,
    IReadOnlyList<ParsedDictationEntry> Entries);

public static class ZipDictationPackParser
{
    public const long MaxZipSizeBytes = 50 * 1024 * 1024;
    public const long MaxSingleAudioSizeBytes = 15 * 1024 * 1024;
    public const long MaxTextEntrySizeBytes = 2 * 1024 * 1024;
    public const long MaxTotalUncompressedBytes = 100 * 1024 * 1024;
    public const int MaxEntries = 200;

    private static readonly Dictionary<string, string> AudioMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".mp3"] = "audio/mpeg",
        [".wav"] = "audio/wav",
        [".ogg"] = "audio/ogg",
        [".m4a"] = "audio/mp4"
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static Result<ParsedDictationPack> Parse(Stream zipStream)
    {
        if (zipStream is null)
        {
            return Result.Failure<ParsedDictationPack>(DictationErrors.EmptyZipFile);
        }

        if (zipStream.CanSeek)
        {
            if (zipStream.Length <= 0)
            {
                return Result.Failure<ParsedDictationPack>(DictationErrors.EmptyZipFile);
            }

            if (zipStream.Length > MaxZipSizeBytes)
            {
                return Result.Failure<ParsedDictationPack>(DictationErrors.ZipTooLarge);
            }
        }

        ZipArchive archive;
        try
        {
            archive = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException)
        {
            return Result.Failure<ParsedDictationPack>(
                DictationErrors.InvalidZipFormat("Tệp tải lên không phải là định dạng ZIP hợp lệ."));
        }

        using (archive)
        {
            if (archive.Entries.Count == 0)
            {
                return Result.Failure<ParsedDictationPack>(DictationErrors.EmptyZipFile);
            }

            if (archive.Entries.Count > MaxEntries)
            {
                return Result.Failure<ParsedDictationPack>(
                    DictationErrors.InvalidZipFormat($"File ZIP chỉ hỗ trợ tối đa {MaxEntries} tệp con."));
            }

            Dictionary<string, ZipArchiveEntry> entriesByNormalizedPath = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, ZipArchiveEntry> entriesByFileName = new(StringComparer.OrdinalIgnoreCase);

            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name))
                {
                    continue; // Directory entry
                }

                string normalizedPath = NormalizeArchivePath(entry.FullName);
                if (normalizedPath.Contains("..", StringComparison.Ordinal) ||
                    Path.IsPathRooted(normalizedPath))
                {
                    return Result.Failure<ParsedDictationPack>(
                        DictationErrors.InvalidZipFormat($"Đường dẫn trong ZIP không hợp lệ: '{entry.FullName}'."));
                }

                entriesByNormalizedPath[normalizedPath] = entry;
                entriesByFileName.TryAdd(entry.Name, entry);
            }

            if (entriesByNormalizedPath.Count == 0)
            {
                return Result.Failure<ParsedDictationPack>(DictationErrors.EmptyZipFile);
            }

            // 1. Prefer manifest.json / answers.json if present
            if (TryFindEntry(entriesByNormalizedPath, entriesByFileName, "manifest.json", out ZipArchiveEntry? manifestEntry) ||
                TryFindEntry(entriesByNormalizedPath, entriesByFileName, "answers.json", out manifestEntry))
            {
                return ParseFromManifest(manifestEntry!, entriesByNormalizedPath, entriesByFileName);
            }

            // 2. Fallback to answers.csv if present
            if (TryFindEntry(entriesByNormalizedPath, entriesByFileName, "answers.csv", out ZipArchiveEntry? csvEntry))
            {
                return ParseFromCsv(csvEntry!, entriesByNormalizedPath, entriesByFileName);
            }

            // 3. Fallback to paired files: <stem>.<audio> + <stem>.txt
            return ParseFromPairedFiles(entriesByNormalizedPath);
        }
    }

    public static byte[] BuildSampleZipBytes()
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var readme = archive.CreateEntry("README.txt");
            using (var writer = new StreamWriter(readme.Open(), Encoding.UTF8))
            {
                writer.WriteLine("HƯỚNG DẪN ĐÓNG GÓI FILE ZIP CHO NGHE & VIẾT LẠI CÂU (ERRIFY)");
                writer.WriteLine();
                writer.WriteLine("Cách 1 (Khuyên dùng - manifest.json):");
                writer.WriteLine("  Đặt các file âm thanh (.mp3, .wav, .ogg, .m4a) cùng với file manifest.json.");
                writer.WriteLine();
                writer.WriteLine("Cách 2 (Ghép cặp file cùng tên):");
                writer.WriteLine("  Đặt các cặp file cùng tên gốc trong ZIP, ví dụ:");
                writer.WriteLine("    01.mp3 + 01.txt (chứa đáp án đúng của 01.mp3)");
                writer.WriteLine("    02.mp3 + 02.txt (chứa đáp án đúng của 02.mp3)");
            }

            var manifest = archive.CreateEntry("manifest.json");
            using (var writer = new StreamWriter(manifest.Open(), Encoding.UTF8))
            {
                string sampleJson = JsonSerializer.Serialize(new
                {
                    title = "Daily Conversation Pack 01",
                    contentLevel = "B1",
                    items = new[]
                    {
                        new
                        {
                            order = 1,
                            title = "Đoạn 1 — Đặt bàn nhà hàng",
                            audioFile = "audio/01.mp3",
                            answerText = "I would like to reserve a table for two at seven o'clock tonight."
                        },
                        new
                        {
                            order = 2,
                            title = "Đoạn 2 — Hỏi đường ra ga tàu",
                            audioFile = "audio/02.mp3",
                            answerText = "Could you tell me the quickest way to get to the central station?"
                        }
                    }
                }, new JsonSerializerOptions { WriteIndented = true });

                writer.Write(sampleJson);
            }

            // Minimal valid silent/placeholder MP3 frame headers so sample zip illustrates real layout
            byte[] sampleAudioBytes = CreateMinimalMp3Stub();
            foreach (string path in new[] { "audio/01.mp3", "audio/02.mp3" })
            {
                var audioEntry = archive.CreateEntry(path);
                using Stream s = audioEntry.Open();
                s.Write(sampleAudioBytes, 0, sampleAudioBytes.Length);
            }
        }

        return ms.ToArray();
    }

    private static Result<ParsedDictationPack> ParseFromManifest(
        ZipArchiveEntry manifestEntry,
        IReadOnlyDictionary<string, ZipArchiveEntry> byPath,
        IReadOnlyDictionary<string, ZipArchiveEntry> byName)
    {
        Result<string> rawJsonResult = ReadEntryAsTextBounded(manifestEntry);
        if (rawJsonResult.IsFailure)
        {
            return Result.Failure<ParsedDictationPack>(rawJsonResult.Error);
        }

        string rawJson = rawJsonResult.Value;
        ManifestRoot? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<ManifestRoot>(rawJson, JsonOptions);
        }
        catch (JsonException ex)
        {
            return Result.Failure<ParsedDictationPack>(
                DictationErrors.InvalidZipFormat($"Không thể đọc manifest.json: {ex.Message}"));
        }

        if (manifest?.Items is null || manifest.Items.Count == 0)
        {
            return Result.Failure<ParsedDictationPack>(
                DictationErrors.InvalidZipFormat("File manifest.json không có danh sách 'items' hợp lệ."));
        }

        if (manifest.Items.Count > MaxEntries)
        {
            return Result.Failure<ParsedDictationPack>(
                DictationErrors.InvalidZipFormat($"Số mục trong manifest.json vượt quá giới hạn tối đa ({MaxEntries})."));
        }

        List<ParsedDictationEntry> parsed = [];
        HashSet<string> usedEntries = new(StringComparer.OrdinalIgnoreCase);
        long totalBytes = 0;
        int autoOrder = 1;

        foreach (ManifestItem item in manifest.Items)
        {
            string audioRef = NormalizeArchivePath(item.AudioFile ?? string.Empty);
            string answer = (item.AnswerText ?? item.Transcript ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(audioRef) || string.IsNullOrWhiteSpace(answer))
            {
                return Result.Failure<ParsedDictationPack>(
                    DictationErrors.InvalidZipFormat("Mỗi mục trong manifest.json bắt buộc có 'audioFile' và 'answerText' (hoặc 'transcript')."));
            }

            if (!TryFindEntry(byPath, byName, audioRef, out ZipArchiveEntry? audioEntry))
            {
                return Result.Failure<ParsedDictationPack>(
                    DictationErrors.InvalidZipFormat($"Không tìm thấy tệp âm thanh '{item.AudioFile}' trong file ZIP."));
            }

            if (!usedEntries.Add(audioEntry!.FullName))
            {
                return Result.Failure<ParsedDictationPack>(
                    DictationErrors.InvalidZipFormat($"Tệp âm thanh '{item.AudioFile}' bị tham chiếu trùng lặp trong manifest.json."));
            }

            Result<ParsedDictationEntry> built = BuildAudioEntry(
                audioEntry,
                item.Order ?? autoOrder,
                string.IsNullOrWhiteSpace(item.Title) ? Path.GetFileNameWithoutExtension(audioEntry.Name) : item.Title.Trim(),
                answer,
                ref totalBytes);

            if (built.IsFailure)
            {
                return Result.Failure<ParsedDictationPack>(built.Error);
            }

            parsed.Add(built.Value);
            autoOrder++;
        }

        return Result.Success(new ParsedDictationPack(
            manifest.Title,
            manifest.ContentLevel,
            parsed.OrderBy(static x => x.OrderIndex).ToList()));
    }

    private static Result<ParsedDictationPack> ParseFromCsv(
        ZipArchiveEntry csvEntry,
        IReadOnlyDictionary<string, ZipArchiveEntry> byPath,
        IReadOnlyDictionary<string, ZipArchiveEntry> byName)
    {
        Result<string> rawCsvResult = ReadEntryAsTextBounded(csvEntry);
        if (rawCsvResult.IsFailure)
        {
            return Result.Failure<ParsedDictationPack>(rawCsvResult.Error);
        }

        string rawCsv = rawCsvResult.Value;
        string[] lines = rawCsv.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 0)
        {
            return Result.Failure<ParsedDictationPack>(
                DictationErrors.InvalidZipFormat("File answers.csv bị trống."));
        }

        List<ParsedDictationEntry> parsed = [];
        HashSet<string> usedEntries = new(StringComparer.OrdinalIgnoreCase);
        long totalBytes = 0;
        int order = 1;

        foreach (string line in lines)
        {
            if (parsed.Count >= MaxEntries)
            {
                return Result.Failure<ParsedDictationPack>(
                    DictationErrors.InvalidZipFormat($"Số mục trong answers.csv vượt quá giới hạn tối đa ({MaxEntries})."));
            }

            List<string> columns = ParseCsvLine(line);
            if (columns.Count < 2)
            {
                continue;
            }

            string col0 = columns[0].Trim();
            if (order == 1 && (col0.Equals("audioFile", StringComparison.OrdinalIgnoreCase) ||
                               col0.Equals("file", StringComparison.OrdinalIgnoreCase)))
            {
                continue; // Header row
            }

            string audioRef = NormalizeArchivePath(col0);
            string answer = columns[1].Trim();
            string title = columns.Count >= 3 && !string.IsNullOrWhiteSpace(columns[2])
                ? columns[2].Trim()
                : Path.GetFileNameWithoutExtension(audioRef);

            if (!TryFindEntry(byPath, byName, audioRef, out ZipArchiveEntry? audioEntry))
            {
                return Result.Failure<ParsedDictationPack>(
                    DictationErrors.InvalidZipFormat($"Không tìm thấy tệp âm thanh '{col0}' khai báo trong answers.csv."));
            }

            if (!usedEntries.Add(audioEntry!.FullName))
            {
                return Result.Failure<ParsedDictationPack>(
                    DictationErrors.InvalidZipFormat($"Tệp âm thanh '{col0}' bị tham chiếu trùng lặp trong answers.csv."));
            }

            if (string.IsNullOrWhiteSpace(answer))
            {
                return Result.Failure<ParsedDictationPack>(
                    DictationErrors.InvalidZipFormat($"Thiếu đáp án cho tệp '{col0}' trong answers.csv."));
            }

            Result<ParsedDictationEntry> built = BuildAudioEntry(audioEntry, order, title, answer, ref totalBytes);
            if (built.IsFailure)
            {
                return Result.Failure<ParsedDictationPack>(built.Error);
            }

            parsed.Add(built.Value);
            order++;
        }

        if (parsed.Count == 0)
        {
            return Result.Failure<ParsedDictationPack>(
                DictationErrors.InvalidZipFormat("File answers.csv không chứa dòng dữ liệu hợp lệ nào."));
        }

        return Result.Success(new ParsedDictationPack(null, null, parsed));
    }

    private static Result<ParsedDictationPack> ParseFromPairedFiles(
        IReadOnlyDictionary<string, ZipArchiveEntry> byPath)
    {
        List<KeyValuePair<string, ZipArchiveEntry>> audioEntries = byPath
            .Where(kv => AudioMimeTypes.ContainsKey(Path.GetExtension(kv.Key)))
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (audioEntries.Count == 0)
        {
            return Result.Failure<ParsedDictationPack>(
                DictationErrors.InvalidZipFormat("Không tìm thấy tệp âm thanh (.mp3, .wav, .ogg, .m4a) hoặc manifest.json trong file ZIP."));
        }

        List<ParsedDictationEntry> parsed = [];
        long totalBytes = 0;
        int order = 1;

        foreach ((string audioPath, ZipArchiveEntry audioEntry) in audioEntries)
        {
            string stem = Path.ChangeExtension(audioPath, null) ?? audioPath;
            string txtPath = stem + ".txt";

            if (!byPath.TryGetValue(txtPath, out ZipArchiveEntry? txtEntry))
            {
                return Result.Failure<ParsedDictationPack>(
                    DictationErrors.InvalidZipFormat(
                        $"Không tìm thấy file đáp án '{Path.GetFileName(txtPath)}' cho '{audioEntry.Name}' (hoặc hãy thêm manifest.json)."));
            }

            Result<string> transcriptResult = ReadEntryAsTextBounded(txtEntry);
            if (transcriptResult.IsFailure)
            {
                return Result.Failure<ParsedDictationPack>(transcriptResult.Error);
            }

            string transcript = transcriptResult.Value.Trim();
            if (string.IsNullOrWhiteSpace(transcript))
            {
                return Result.Failure<ParsedDictationPack>(
                    DictationErrors.InvalidZipFormat($"Tệp đáp án '{txtEntry.Name}' bị trống."));
            }

            string title = Path.GetFileNameWithoutExtension(audioEntry.Name);
            Result<ParsedDictationEntry> built = BuildAudioEntry(audioEntry, order, title, transcript, ref totalBytes);
            if (built.IsFailure)
            {
                return Result.Failure<ParsedDictationPack>(built.Error);
            }

            parsed.Add(built.Value);
            order++;
        }

        return Result.Success(new ParsedDictationPack(null, null, parsed));
    }

    private static Result<ParsedDictationEntry> BuildAudioEntry(
        ZipArchiveEntry audioEntry,
        int orderIndex,
        string title,
        string transcript,
        ref long totalDecompressedBytes)
    {
        string ext = Path.GetExtension(audioEntry.Name);
        if (!AudioMimeTypes.TryGetValue(ext, out string? contentType))
        {
            return Result.Failure<ParsedDictationEntry>(
                DictationErrors.InvalidZipFormat($"Định dạng âm thanh '{ext}' của '{audioEntry.Name}' không được hỗ trợ."));
        }

        if (audioEntry.Length <= 0)
        {
            return Result.Failure<ParsedDictationEntry>(
                DictationErrors.InvalidZipFormat($"Tệp âm thanh '{audioEntry.Name}' bị rỗng."));
        }

        if (audioEntry.Length > MaxSingleAudioSizeBytes)
        {
            return Result.Failure<ParsedDictationEntry>(
                DictationErrors.InvalidZipFormat($"Tệp âm thanh '{audioEntry.Name}' vượt quá 15 MB."));
        }

        long remainingTotal = MaxTotalUncompressedBytes - totalDecompressedBytes;
        long effectiveLimit = Math.Min(MaxSingleAudioSizeBytes, remainingTotal);
        if (effectiveLimit <= 0)
        {
            return Result.Failure<ParsedDictationEntry>(
                DictationErrors.InvalidZipFormat("Tổng dung lượng giải nén của file ZIP vượt quá giới hạn cho phép (100 MB)."));
        }

        Result<byte[]> bytesResult = ReadEntryBytesBounded(audioEntry, effectiveLimit, $"Tệp âm thanh '{audioEntry.Name}'");
        if (bytesResult.IsFailure)
        {
            return Result.Failure<ParsedDictationEntry>(bytesResult.Error);
        }

        byte[] bytes = bytesResult.Value;
        if (bytes.Length == 0)
        {
            return Result.Failure<ParsedDictationEntry>(
                DictationErrors.InvalidZipFormat($"Tệp âm thanh '{audioEntry.Name}' bị rỗng."));
        }

        totalDecompressedBytes += bytes.Length;

        return Result.Success(new ParsedDictationEntry(
            orderIndex,
            title,
            transcript,
            Path.GetFileName(audioEntry.Name),
            contentType,
            bytes));
    }

    private static bool TryFindEntry(
        IReadOnlyDictionary<string, ZipArchiveEntry> byPath,
        IReadOnlyDictionary<string, ZipArchiveEntry> byName,
        string key,
        out ZipArchiveEntry? entry)
    {
        string normalized = NormalizeArchivePath(key);
        if (byPath.TryGetValue(normalized, out entry))
        {
            return true;
        }

        string fileName = Path.GetFileName(normalized);
        return byName.TryGetValue(fileName, out entry);
    }

    private static string NormalizeArchivePath(string path) =>
        path.Replace('\\', '/').Trim().TrimStart('/');

    private static Result<string> ReadEntryAsTextBounded(ZipArchiveEntry entry)
    {
        Result<byte[]> bytesResult = ReadEntryBytesBounded(entry, MaxTextEntrySizeBytes, $"Tệp văn bản '{entry.Name}'");
        if (bytesResult.IsFailure)
        {
            return Result.Failure<string>(bytesResult.Error);
        }

        using var ms = new MemoryStream(bytesResult.Value);
        using var reader = new StreamReader(ms, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return Result.Success(reader.ReadToEnd());
    }

    private static Result<byte[]> ReadEntryBytesBounded(ZipArchiveEntry entry, long maxBytes, string label)
    {
        using var ms = new MemoryStream();
        using Stream entryStream = entry.Open();
        byte[] buffer = new byte[8192];
        long totalRead = 0;

        int bytesRead;
        while ((bytesRead = entryStream.Read(buffer, 0, buffer.Length)) > 0)
        {
            totalRead += bytesRead;
            if (totalRead > maxBytes)
            {
                return Result.Failure<byte[]>(
                    DictationErrors.InvalidZipFormat($"{label} vượt quá giới hạn dung lượng giải nén cho phép."));
            }

            ms.Write(buffer, 0, bytesRead);
        }

        return Result.Success(ms.ToArray());
    }

    private static List<string> ParseCsvLine(string line)
    {
        List<string> fields = [];
        var current = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        fields.Add(current.ToString());
        return fields;
    }

    private static byte[] CreateMinimalMp3Stub()
    {
        // Minimal valid MPEG1 Layer3 frame header + zero padding
        byte[] frame = new byte[417];
        frame[0] = 0xFF;
        frame[1] = 0xFB;
        frame[2] = 0x90;
        frame[3] = 0x00;
        return frame;
    }

    private sealed class ManifestRoot
    {
        public string? Title { get; set; }
        public string? ContentLevel { get; set; }
        public List<ManifestItem> Items { get; set; } = [];
    }

    private sealed class ManifestItem
    {
        public int? Order { get; set; }
        public string? Title { get; set; }
        public string? AudioFile { get; set; }
        public string? AnswerText { get; set; }
        [JsonPropertyName("transcript")]
        public string? Transcript { get; set; }
    }
}
