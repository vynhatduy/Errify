using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.SampleSeed;

namespace Errify.QuestionBank.Infrastructure.Seed;

public sealed class EmbeddedSampleQuestionSeedProvider : ISampleQuestionSeedProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly Lazy<IReadOnlyList<SampleSeedQuestionItem>> CachedQuestions =
        new(LoadAllEmbeddedQuestions, LazyThreadSafetyMode.ExecutionAndPublication);

    public IReadOnlyList<SampleSeedQuestionItem> GetQuestions() => CachedQuestions.Value;

    private static IReadOnlyList<SampleSeedQuestionItem> LoadAllEmbeddedQuestions()
    {
        Assembly assembly = typeof(EmbeddedSampleQuestionSeedProvider).Assembly;
        const string resourceMarker = ".Seed.SampleQuestions.v1.";

        string[] resourceNames = assembly.GetManifestResourceNames()
            .Where(static name => name.Contains(resourceMarker, StringComparison.Ordinal) &&
                                  name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(static name => name, StringComparer.Ordinal)
            .ToArray();

        var results = new List<SampleSeedQuestionItem>(SampleQuestionSeedCatalog.ExpectedTotalCount);

        foreach (string resourceName in resourceNames)
        {
            using Stream? stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                continue;
            }

            List<SampleSeedQuestionItem>? items =
                JsonSerializer.Deserialize<List<SampleSeedQuestionItem>>(stream, JsonOptions);

            if (items is not null)
            {
                results.AddRange(items);
            }
        }

        return results;
    }
}
