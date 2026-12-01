using System.Text.RegularExpressions;
using Errify.Tests.E2E.Infrastructure;
using FluentAssertions;
using Microsoft.Playwright;
using Xunit.Abstractions;
using static Microsoft.Playwright.Assertions;

namespace Errify.Tests.E2E;

[Trait("Category", "E2E")]
public sealed class GoldenPathJourneyTests : IClassFixture<ErrifyE2EFixture>
{
    private readonly ErrifyE2EFixture _fixture;
    private readonly ITestOutputHelper _output;

    public GoldenPathJourneyTests(ErrifyE2EFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    [Fact]
    public async Task User_GoldenPath_Journey_ShouldSucceed()
    {
        string uniqueEmail = $"e2e-{Guid.NewGuid():N}@errify.test";
        const string password = "ErrifyE2E!2026";
        string artifactDir = Path.Combine(_fixture.ArtifactsDirectory, nameof(User_GoldenPath_Journey_ShouldSucceed));
        string videoDir = Path.Combine(artifactDir, "videos");

        IBrowserContext context = await _fixture.CreateContextAsync(videoDir);
        await context.Tracing.StartAsync(new TracingStartOptions
        {
            Title = nameof(User_GoldenPath_Journey_ShouldSucceed),
            Screenshots = true,
            Snapshots = true,
            Sources = true
        });

        IPage page = await context.NewPageAsync();
        List<string> consoleErrors = [];
        page.Console += (_, msg) =>
        {
            if (msg.Type is "error" or "warning")
            {
                consoleErrors.Add($"[{msg.Type}] {msg.Text}");
            }
        };
        page.PageError += (_, err) => consoleErrors.Add($"[pageerror] {err}");

        bool testSucceeded = false;
        bool tracingStopped = false;

        try
        {

            // 1. Landing & Register
            await page.GotoAsync("/", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await Expect(page.Locator("#landing-heading")).ToBeVisibleAsync();

            await page.Locator("section.landing-hero a[href='/register']").ClickAsync();
            await Expect(page.Locator("#register-heading")).ToBeVisibleAsync();

            await page.Locator("#register-email").FillAsync(uniqueEmail);
            await page.Locator("#register-password").FillAsync(password);
            await page.Locator("#register-confirm").FillAsync(password);
            await page.Locator("button[type='submit']").ClickAsync();

            await Expect(page.Locator(".register-success")).ToBeVisibleAsync();
            await Expect(page.Locator(".register-success")).ToContainTextAsync(uniqueEmail);

            // 2. Login -> Dashboard
            await page.Locator(".register-success a[href='/login']").ClickAsync();
            await Expect(page.Locator("#login-heading")).ToBeVisibleAsync();

            await page.Locator("#login-email").FillAsync(uniqueEmail);
            await page.Locator("#login-password").FillAsync(password);
            await page.Locator("button[type='submit']").ClickAsync();

            await Expect(page.Locator("#dashboard-heading")).ToBeVisibleAsync();
            await Expect(page.Locator(".stats-grid")).ToBeVisibleAsync();

            // Verify F5 / full browser reload preserves the authenticated HttpOnly cookie session
            await page.ReloadAsync(new PageReloadOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await Expect(page.Locator("#dashboard-heading")).ToBeVisibleAsync();
            await Expect(page.Locator(".notif-bell-btn")).ToBeVisibleAsync();
            await Expect(page.Locator(".streak-value")).ToContainTextAsync("0 ngày liên tiếp");
            await Expect(page.Locator("article[aria-labelledby='xp-card-title'] .stat-value")).ToContainTextAsync("0 XP");

            // 3. Start Practice Session (3 C2 questions) & Answer Q1 WRONG
            await page.Locator(".hero-actions a[href='/practice']").ClickAsync();
            await Expect(page.Locator("#question-count")).ToBeVisibleAsync();

            await page.Locator("#question-count").SelectOptionAsync("3");
            await page.Locator("#content-level").SelectOptionAsync("C2");
            await page.GetByRole(AriaRole.Button, new() { Name = "Bắt đầu phiên luyện tập ngay" }).ClickAsync();

            await Expect(page.Locator(".question-card")).ToBeVisibleAsync();
            await Expect(page.Locator("#question-prompt")).ToBeVisibleAsync();

            string q1Prompt = (await page.Locator("#question-prompt").InnerTextAsync()).Trim();
            _fixture.SeededQuestions.Should().ContainKey(q1Prompt);
            ErrifyE2EFixture.QuestionChoiceExpectation q1Choice = _fixture.SeededQuestions[q1Prompt];

            await ClickOptionByExactTextAsync(page, q1Choice.WrongOptionText);
            await page.GetByRole(AriaRole.Button, new() { Name = "Nộp đáp án lên máy chủ để chấm điểm" }).ClickAsync();

            await Expect(page.Locator(".feedback-incorrect")).ToBeVisibleAsync();

            // 4. AI Tutor SSE Streaming Explanation
            await page.GetByRole(AriaRole.Button, new() { Name = "Mở Gia sư AI giải thích chi tiết lỗi sai" }).ClickAsync();
            await Expect(page.Locator(".tutor-panel")).ToBeVisibleAsync();
            await Expect(page.Locator(".bubble-ai .bubble-markdown")).ToBeVisibleAsync();
            await Expect(page.Locator(".bubble-ai .bubble-actions")).ToBeVisibleAsync(new() { Timeout = 20_000 });
            await Expect(page.Locator(".typing-indicator")).ToBeHiddenAsync();

            string tutorText = (await page.Locator(".bubble-ai .bubble-markdown").InnerTextAsync()).Trim();
            tutorText.Should().NotBeNullOrWhiteSpace();

            // 5. Microphone STT Recording & Transcription
            ILocator micButton = page.Locator(".voice-answer-row .mic-btn");
            await Expect(micButton).ToBeEnabledAsync();
            await micButton.ClickAsync();
            await Expect(micButton).ToHaveAttributeAsync("aria-pressed", "true");
            await page.WaitForFunctionAsync("() => window.errifyRecorder && window.errifyRecorder.hasAnyChunks() === true");

            await micButton.ClickAsync();
            await Expect(page.Locator("#spoken-transcript-box")).ToHaveValueAsync(
                "She walks to school every morning.",
                new() { Timeout = 15_000 });

            // 6. Complete Remaining Questions (Q2 & Q3 Correctly)
            await page.GetByRole(AriaRole.Button, new() { Name = "Chuyển sang câu hỏi tiếp theo" }).ClickAsync();
            string previousPrompt = q1Prompt;

            for (int step = 2; step <= 3; step++)
            {
                await Expect(page.Locator("#question-prompt")).Not.ToHaveTextAsync(previousPrompt);
                string currentPrompt = (await page.Locator("#question-prompt").InnerTextAsync()).Trim();
                _fixture.SeededQuestions.Should().ContainKey(currentPrompt);
                ErrifyE2EFixture.QuestionChoiceExpectation choice = _fixture.SeededQuestions[currentPrompt];

                await ClickOptionByExactTextAsync(page, choice.CorrectOptionText);
                await page.GetByRole(AriaRole.Button, new() { Name = "Nộp đáp án lên máy chủ để chấm điểm" }).ClickAsync();
                await Expect(page.Locator(".feedback-correct")).ToBeVisibleAsync();
                await DismissCardUnlockModalsIfPresentAsync(page);

                string advanceLabel = step < 3 ? "Chuyển sang câu hỏi tiếp theo" : "Xem tổng kết phiên học";
                await page.GetByRole(AriaRole.Button, new() { Name = advanceLabel }).ClickAsync();
                previousPrompt = currentPrompt;
            }

            await Expect(page.Locator(".summary-card")).ToBeVisibleAsync();

            // 7. Return to Dashboard -> Verify Streak = 1, XP > 0, and Top Errors recorded
            await page.Locator(".summary-actions a[href='/']").ClickAsync();
            await Expect(page.Locator("#dashboard-heading")).ToBeVisibleAsync();

            await WaitForDashboardGamificationSyncAsync(page);

            await Expect(page.Locator(".streak-value")).ToContainTextAsync("1 ngày liên tiếp");
            await Expect(page.Locator("article[aria-labelledby='xp-card-title'] .stat-value")).ToHaveTextAsync(
                new Regex(@"^[1-9]\d*\s*XP$"));
            await Expect(page.Locator(".error-list .error-row").First).ToBeVisibleAsync();

            // 8. Trigger Daily Review Queue ("Ôn tập ngay") & Verify Real-time SignalR Toast Popup
            await page.Locator("button.cta-review").ClickAsync();
            await Expect(page).ToHaveURLAsync(new Regex(@".*/review$"));
            await Expect(page.Locator("#review-heading")).ToBeVisibleAsync();

            ILocator toastStack = page.Locator("section.toast-stack");
            await Expect(toastStack).ToHaveAttributeAsync("role", "status");
            await Expect(toastStack).ToHaveAttributeAsync("aria-live", "polite");
            await Expect(page.Locator(".toast-stack .errify-toast").First).ToBeVisibleAsync(new() { Timeout = 15_000 });

            testSucceeded = true;
        }
        catch
        {
            Directory.CreateDirectory(artifactDir);

            try
            {
                await page.ScreenshotAsync(new PageScreenshotOptions
                {
                    Path = Path.Combine(artifactDir, "failure-screenshot.png"),
                    FullPage = true
                });
            }
            catch
            {
                // Ignore screenshot failure so original test error is preserved.
            }

            try
            {
                await context.Tracing.StopAsync(new TracingStopOptions
                {
                    Path = Path.Combine(artifactDir, "trace.zip")
                });
                tracingStopped = true;
            }
            catch
            {
                // Ignore trace export failure so original test error is preserved.
            }

            try
            {
                string bellLabel = await page.Locator(".notif-bell-btn").GetAttributeAsync("aria-label") ?? "<none>";
                string toastHtml = await page.Locator("section.toast-stack").InnerHTMLAsync();
                string mainText = await page.Locator("main").InnerTextAsync();

                List<string> diagnosticLines =
                [
                    $"Failed at URL: {page.Url}",
                    $"Bell aria-label: {bellLabel}",
                    $"Toast stack HTML: '{toastHtml}'",
                    $"Main text snapshot:{Environment.NewLine}{mainText}"
                ];

                if (consoleErrors.Count > 0)
                {
                    diagnosticLines.Add($"Browser console/errors:{Environment.NewLine}{string.Join(Environment.NewLine, consoleErrors)}");
                }

                string diagnosticReport = string.Join(Environment.NewLine, diagnosticLines);
                _output.WriteLine(diagnosticReport);
                await File.WriteAllTextAsync(Path.Combine(artifactDir, "failure-diagnostics.txt"), diagnosticReport);
            }
            catch
            {
                // Ignore diagnostic capture failure so original test error is preserved.
            }

            throw;
        }
        finally
        {
            if (!tracingStopped)
            {
                try
                {
                    await context.Tracing.StopAsync();
                }
                catch
                {
                    // Ignore trace stop cleanup failure.
                }
            }

            await context.CloseAsync();

            if (testSucceeded && Directory.Exists(artifactDir))
            {
                Directory.Delete(artifactDir, recursive: true);
            }
        }
    }

    private static async Task DismissCardUnlockModalsIfPresentAsync(IPage page)
    {
        ILocator unlockDialog = page.Locator(".unlock-backdrop[role='dialog']");
        ILocator titleLocator = unlockDialog.Locator("#unlock-card-title");

        for (int guard = 0; guard < 10 && await unlockDialog.IsVisibleAsync(); guard++)
        {
            string currentTitle = (await titleLocator.InnerTextAsync()).Trim();
            await unlockDialog.GetByRole(AriaRole.Button, new() { Name = "Tiếp tục luyện tập" }).ClickAsync();
            await page.WaitForFunctionAsync(
                "prevTitle => { const el = document.querySelector('.unlock-backdrop #unlock-card-title'); return !el || el.textContent.trim() !== prevTitle; }",
                currentTitle);
        }

        await Expect(unlockDialog).ToBeHiddenAsync();
    }

    private static async Task ClickOptionByExactTextAsync(IPage page, string optionText)
    {
        ILocator optionButton = page.Locator(".option-btn")
            .Filter(new() { Has = page.Locator(".option-text").GetByText(optionText, new() { Exact = true }) })
            .First;

        await Expect(optionButton).ToBeEnabledAsync();
        await optionButton.ClickAsync();
    }

    private static async Task WaitForDashboardGamificationSyncAsync(IPage page)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (!deadline.IsCancellationRequested)
        {
            await Expect(page.Locator(".stats-grid")).ToBeVisibleAsync();

            string streakText = await page.Locator(".streak-value").InnerTextAsync();
            string xpText = await page.Locator("article[aria-labelledby='xp-card-title'] .stat-value").InnerTextAsync();
            int errorCount = await page.Locator(".error-list .error-row").CountAsync();

            if (streakText.Contains("1 ngày liên tiếp", StringComparison.Ordinal) &&
                Regex.IsMatch(xpText.Trim(), @"^[1-9]\d*\s*XP$") &&
                errorCount > 0)
            {
                return;
            }

            // Navigate via SPA NavMenu links so Blazor Interactive Server keeps the same circuit & auth store.
            await page.Locator("nav.primary-nav a[href='/practice']").ClickAsync();
            await Expect(page.Locator("#practice-heading")).ToBeVisibleAsync();
            await page.Locator("nav.primary-nav a[href='/']").ClickAsync();
            await Expect(page.Locator("#dashboard-heading")).ToBeVisibleAsync();
        }
    }
}
