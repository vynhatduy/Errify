using System.Reflection;
using Errify.Web.Models;
using FluentAssertions;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
[Trait("Invariant", "INV-01")]
public sealed class WebInv01GuardrailTests
{
    private static readonly string[] ForbiddenClientAnswerProperties =
    [
        "IsCorrect",
        "CorrectAnswer",
        "CorrectOptionId",
        "ExplanationVi"
    ];

    [Fact]
    public void LearnerQuestionAndReviewViewModels_MustNotExposeAnswerOrExplanationProperties()
    {
        Type[] viewModelTypes =
        [
            typeof(LearningSessionViewModel),
            typeof(SessionQuestionViewModel),
            typeof(AnswerOptionViewModel),
            typeof(DailyReviewQueueViewModel),
            typeof(DailyReviewItemViewModel),
            typeof(DailyReviewOptionViewModel)
        ];

        foreach (Type type in viewModelTypes)
        {
            string[] propertyNames = type
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(static p => p.Name)
                .ToArray();

            foreach (string forbidden in ForbiddenClientAnswerProperties)
            {
                propertyNames.Should().NotContain(
                    forbidden,
                    $"{type.Name} must obey INV-01 (Dumb Client) and never leak {forbidden}.");
            }
        }
    }

    [Fact]
    public void SubmitAnswerResultViewModel_ShouldExposeBackendFeedbackOnlyAfterSubmit()
    {
        string[] propertyNames = typeof(SubmitAnswerResultViewModel)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(static p => p.Name)
            .ToArray();

        propertyNames.Should().Contain("IsCorrect");
        propertyNames.Should().Contain("ExplanationVi");
        propertyNames.Should().Contain("CurrentScore");
    }

    [Fact]
    public void WebProjectSource_ShouldNeverStoreTokensInBrowserStorage()
    {
        string webRoot = Path.Combine(FindSolutionRoot(), "src", "Host", "Errify.Web");
        List<string> sourceFiles = Directory
            .EnumerateFiles(webRoot, "*.*", SearchOption.AllDirectories)
            .Where(static path =>
            {
                string normalized = path.Replace('\\', '/');
                return !normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                    && !normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
                    && (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                        || path.EndsWith(".razor", StringComparison.OrdinalIgnoreCase)
                        || path.EndsWith(".js", StringComparison.OrdinalIgnoreCase));
            })
            .ToList();

        sourceFiles.Should().NotBeEmpty();

        foreach (string file in sourceFiles)
        {
            string content = File.ReadAllText(file);
            content.Should().NotContain("localStorage", $"{file} must never touch localStorage for auth state.");
            content.Should().NotContain("sessionStorage", $"{file} must never touch sessionStorage for auth state.");
        }
    }

    [Fact]
    public void PracticePage_ShouldIncludeWcagAccessibilityAndKeyboardNavigation()
    {
        string practiceRazor = Path.Combine(
            FindSolutionRoot(),
            "src",
            "Host",
            "Errify.Web",
            "Components",
            "Pages",
            "Practice.razor");

        File.Exists(practiceRazor).Should().BeTrue();
        string markup = File.ReadAllText(practiceRazor);

        markup.Should().Contain("role=\"radiogroup\"");
        markup.Should().Contain("role=\"radio\"");
        markup.Should().Contain("aria-label");
        markup.Should().Contain("aria-live");
        markup.Should().Contain("@onkeydown");
        markup.Should().Contain("\"1\"");
        markup.Should().Contain("\"2\"");
        markup.Should().Contain("\"3\"");
        markup.Should().Contain("\"4\"");
        markup.Should().Contain("\"Enter\"");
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

        throw new InvalidOperationException("Could not locate Errify.sln.");
    }
}
