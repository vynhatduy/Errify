using System.Reflection;
using Errify.AdaptiveLearning.Domain.Enums;
using Errify.Learning.Domain.Enums;
using Errify.Notifications.Domain.Enums;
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

        // Explicit allowlist of non-auth UI preference keys (theme, last selected CEFR level, dictation resume state).
        HashSet<string> allowedLocalStorageFiles = new(StringComparer.OrdinalIgnoreCase)
        {
            "Components/App.razor",
            "wwwroot/js/themeToggle.js",
            "Components/Pages/Practice.razor",
            "Components/Pages/Dictation.razor",
            "Components/Pages/Review.razor",
            "Components/Pages/Home.razor"
        };

        foreach (string file in sourceFiles)
        {
            string content = File.ReadAllText(file);
            string relativePath = Path.GetRelativePath(webRoot, file).Replace('\\', '/');
            if (!allowedLocalStorageFiles.Contains(relativePath))
            {
                content.Should().NotContain("localStorage", $"{file} must never touch localStorage for auth state.");
            }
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

    [Fact]
    public void WebViewModelEnums_ShouldMatchBackendDomainNumericValues()
    {
        ((int)LearningSessionStatusView.Active).Should().Be((int)LearningSessionStatus.Active);
        ((int)LearningSessionStatusView.Completed).Should().Be((int)LearningSessionStatus.Completed);

        ((int)SessionQuestionStatusView.Pending).Should().Be((int)SessionQuestionStatus.Pending);
        ((int)SessionQuestionStatusView.Correct).Should().Be((int)SessionQuestionStatus.Correct);
        ((int)SessionQuestionStatusView.Incorrect).Should().Be((int)SessionQuestionStatus.Incorrect);

        ((int)DailyReviewQueueStatusView.Pending).Should().Be((int)DailyReviewQueueStatus.Pending);
        ((int)DailyReviewQueueStatusView.Completed).Should().Be((int)DailyReviewQueueStatus.Completed);

        ((int)NotificationTypeView.System).Should().Be((int)NotificationType.System);
        ((int)NotificationTypeView.Gamification).Should().Be((int)NotificationType.Gamification);
        ((int)NotificationTypeView.AdaptiveLearning).Should().Be((int)NotificationType.AdaptiveLearning);
    }

    [Fact]
    public void AppRazor_ShouldUseRootRelativeVersionedCssAndJsAssets()
    {
        string appRazor = Path.Combine(
            FindSolutionRoot(),
            "src",
            "Host",
            "Errify.Web",
            "Components",
            "App.razor");

        File.Exists(appRazor).Should().BeTrue();
        string markup = File.ReadAllText(appRazor);

        markup.Should().Contain("href=\"/app.css?v=@AssetVersion\"");
        markup.Should().Contain("href=\"/Errify.Web.styles.css?v=@AssetVersion\"");
        markup.Should().Contain("src=\"/js/authSession.js?v=@AssetVersion\"");
        markup.Should().Contain("src=\"/_framework/blazor.web.js\"");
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
