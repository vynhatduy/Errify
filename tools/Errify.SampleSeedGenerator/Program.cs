using Errify.ErrorAnalysis.Domain.Seed;
using Errify.QuestionBank.Application.SampleSeed;
using Errify.SampleSeedGenerator.Core;
using Errify.SampleSeedGenerator.Recipes;

namespace Errify.SampleSeedGenerator;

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

        // Verify catalog matches StarterTaxonomyV1 100%
        HashSet<string> taxonomyCodes = StarterTaxonomyV1.ErrorPatterns
            .Select(static p => p.Code)
            .ToHashSet(StringComparer.Ordinal);

        if (!taxonomyCodes.SetEquals(SampleQuestionSeedCatalog.PatternCodeSet))
        {
            Console.Error.WriteLine("ERROR: SampleQuestionSeedCatalog.AllPatternCodes does not match StarterTaxonomyV1.ErrorPatterns!");
            return 2;
        }

        IReadOnlyList<SampleSeedQuestionItem> items = GenerateAllItems();
        SampleSeedValidationReport report = SampleQuestionSeedValidator.Validate(items, requireCompleteCatalog: true);

        if (!report.IsValid)
        {
            Console.Error.WriteLine($"VALIDATION FAILED: {report.Issues.Count} issues across {report.TotalQuestions} questions.");
            foreach (SampleSeedValidationIssue issue in report.Issues.Take(50))
            {
                Console.Error.WriteLine($"  [{issue.RuleCode}] {issue.ExternalKey}: {issue.Message}");
            }

            return 1;
        }

        Console.WriteLine($"VALIDATED OK: {report.TotalQuestions} questions across {SampleQuestionSeedCatalog.AllPatternCodes.Count} patterns x {SampleQuestionSeedCatalog.AllLevels.Count} levels.");

        if (!string.IsNullOrWhiteSpace(outputDir))
        {
            SeedGeneratorEngine.WritePerPatternJsonFiles(outputDir, items);
            Console.WriteLine($"WROTE 38 JSON files to: {Path.GetFullPath(outputDir)}");
        }

        return 0;
    }

    public static IReadOnlyList<SampleSeedQuestionItem> GenerateAllItems()
    {
        List<IPatternRecipe> recipes =
        [
            .. VerbTensesRecipes.All(),
            .. SubjectVerbRecipes.All(),
            .. ArticlesRecipes.All(),
            .. PrepositionsRecipes.All(),
            .. WordFormRecipes.All(),
            .. ModifiersRecipes.All(),
            .. VerbPatternsRecipes.All(),
            .. ClausesPassiveRecipes.All(),
            .. SyntaxRecipes.All(),
            .. CollocationMechanicsRecipes.All()
        ];

        return SeedGeneratorEngine.GenerateAll(recipes);
    }
}
