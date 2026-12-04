using Errify.ReflexSeedGenerator.Core;

namespace Errify.ReflexSeedGenerator;

public static class Program
{
    public static int Main(string[] args)
    {
        string? outputDir = null;
        for (int i = 0; i < args.Length; i++)
        {
            if ((args[i] == "--out" || args[i] == "-o") && i + 1 < args.Length)
            {
                outputDir = args[++i];
            }
        }

        Dictionary<TenseGenerationSpec, List<ReflexSeedItem>> generated = ReflexSeedGeneratorEngine.GenerateAll();
        int total = generated.Values.Sum(static list => list.Count);

        Console.WriteLine($"VALIDATED OK: {total} reflex sentences across {generated.Count} tenses ({ReflexSeedGeneratorEngine.TargetCountPerTense} each).");
        foreach ((TenseGenerationSpec spec, List<ReflexSeedItem> items) in generated)
        {
            int irregularCount = items.Count(static x => x.IsIrregular);
            Console.WriteLine($"  - {spec.TenseGroup,-26}: {items.Count} items (irregular: {irregularCount}) -> {spec.FileName}");
        }

        if (!string.IsNullOrWhiteSpace(outputDir))
        {
            ReflexSeedGeneratorEngine.WriteJsonFiles(outputDir, generated);
            Console.WriteLine($"WROTE {generated.Count} JSON files to: {Path.GetFullPath(outputDir)}");
        }

        return 0;
    }
}
