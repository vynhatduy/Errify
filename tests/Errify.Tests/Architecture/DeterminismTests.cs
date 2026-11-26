using System.Text.RegularExpressions;
using FluentAssertions;

namespace Errify.Tests.Architecture;

[Trait("Category", "Unit")]
[Trait("Invariant", "INV-10")]
public sealed partial class DeterminismTests
{
    private const string AllowedRandomSharedRelativePath = "SharedKernel/Errify.SharedKernel/Time/SystemRandom.cs";

    private static readonly (string Name, Regex Pattern, string? AllowedRelativePath)[] ForbiddenPatterns =
    [
        ("DateTime.Now", DateTimeNowRegex(), null),
        ("DateTime.UtcNow", DateTimeUtcNowRegex(), null),
        ("DateTimeOffset.Now", DateTimeOffsetNowRegex(), null),
        ("DateTimeOffset.UtcNow", DateTimeOffsetUtcNowRegex(), null),
        ("new Random(...)", NewRandomRegex(), null),
        ("Random.Shared", RandomSharedRegex(), AllowedRandomSharedRelativePath)
    ];

    [Fact]
    public void SourceCode_InSrcDirectory_ShouldNotUseNonDeterministicTimeOrRandomApis()
    {
        string srcDirectory = Path.Combine(FindSolutionRoot(), "src");
        Directory.Exists(srcDirectory).Should().BeTrue();

        List<string> sourceFiles = Directory
            .EnumerateFiles(srcDirectory, "*.*", SearchOption.AllDirectories)
            .Where(static path => !IsBuildArtifactPath(path) && IsAuditedSourceExtension(path))
            .OrderBy(static path => path, StringComparer.Ordinal)
            .ToList();

        sourceFiles.Should().NotBeEmpty("Expected C# and Razor source files under src/ to verify determinism.");

        var violations = new List<string>();

        foreach (string filePath in sourceFiles)
        {
            string relativePath = Path.GetRelativePath(srcDirectory, filePath).Replace('\\', '/');
            string rawContent = File.ReadAllText(filePath);
            string codeWithoutComments = StripCommentsPreservingLines(rawContent);
            string[] lines = codeWithoutComments.Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                foreach ((string name, Regex pattern, string? allowedPath) in ForbiddenPatterns)
                {
                    if (allowedPath is not null &&
                        string.Equals(relativePath, allowedPath, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (pattern.IsMatch(line))
                    {
                        violations.Add($"{relativePath}:{i + 1} uses forbidden {name}");
                    }
                }
            }
        }

        violations.Should().BeEmpty(
            "All production code must inject TimeProvider and IRandom instead of calling system clock, new Random(), or Random.Shared directly (INV-10).");
    }

    private static bool IsAuditedSourceExtension(string filePath)
    {
        return filePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            || filePath.EndsWith(".razor", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsBuildArtifactPath(string filePath)
    {
        string normalized = filePath.Replace('\\', '/');
        return normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase);
    }

    private static string StripCommentsPreservingLines(string source)
    {
        return CommentRegex().Replace(source, static match =>
        {
            string value = match.Value;
            if (value.StartsWith("/*", StringComparison.Ordinal) || value.StartsWith("@*", StringComparison.Ordinal))
            {
                int newlineCount = value.Count(static ch => ch == '\n');
                return newlineCount == 0 ? string.Empty : new string('\n', newlineCount);
            }

            return value.StartsWith("//", StringComparison.Ordinal) ? string.Empty : value;
        });
    }

    private static string FindSolutionRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Errify.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not locate Errify.sln root directory.");
    }

    [GeneratedRegex(@"""(?:\\.|[^""\\])*""|@""(?:""""|[^""])*""|/\*[\s\S]*?\*/|@\*[\s\S]*?\*@|//[^\r\n]*", RegexOptions.Compiled)]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"\bDateTime\.Now\b", RegexOptions.Compiled)]
    private static partial Regex DateTimeNowRegex();

    [GeneratedRegex(@"\bDateTime\.UtcNow\b", RegexOptions.Compiled)]
    private static partial Regex DateTimeUtcNowRegex();

    [GeneratedRegex(@"\bDateTimeOffset\.Now\b", RegexOptions.Compiled)]
    private static partial Regex DateTimeOffsetNowRegex();

    [GeneratedRegex(@"\bDateTimeOffset\.UtcNow\b", RegexOptions.Compiled)]
    private static partial Regex DateTimeOffsetUtcNowRegex();

    [GeneratedRegex(@"\bnew\s+Random\s*\(", RegexOptions.Compiled)]
    private static partial Regex NewRandomRegex();

    [GeneratedRegex(@"\bRandom\.Shared\b", RegexOptions.Compiled)]
    private static partial Regex RandomSharedRegex();
}
