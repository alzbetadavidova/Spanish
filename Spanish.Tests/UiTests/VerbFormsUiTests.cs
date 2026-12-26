using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Spanish.Core;
using Spanish.ViewModels;
using Spanish.Views;

namespace Spanish.Tests.UiTests;

/// <summary>
/// The verb forms at the widths they are seen at: a column per tense where there is room, and a tense to a line where
/// a column would break "hablábamos" in the middle. The switch rests on style precedence, so it is checked on screen.
/// </summary>
public class VerbFormsUiTests
{
    private static Window Show(Control content, double width)
    {
        var window = new Window { Width = width, Height = 900, Content = content };
        window.Show();
        // Narrow measures the control after the first layout pass, so let that pass and the reflow it causes run.
        Dispatcher.UIThread.RunJobs();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static List<string> VisibleTexts(Visual root) =>
        root.GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text))
            .Select(t => t.Text!)
            .ToList();

    private static VerbFormsTable Table() => new() { DataContext = new VerbFormsTableViewModel(TestData.Hablar()) };

    [AvaloniaTest]
    public void FormsTable_Wide_ShowsAColumnPerTense()
    {
        var window = Show(Table(), 700);

        var texts = VisibleTexts(window);
        Assert.Multiple(() =>
        {
            Assert.That(texts, Does.Contain("ellos / ellas / ustedes"));
            Assert.That(texts, Does.Contain("hablábamos"));
            Assert.That(texts, Does.Contain("Imperfect"));
            Assert.That(texts.Any(t => t.Contains(" · ")), Is.False, "the narrow lines show next to the columns");
        });
    }

    [AvaloniaTest]
    public void FormsTable_Phone_ShowsATenseToALine()
    {
        var window = Show(Table(), 360);

        var texts = VisibleTexts(window);
        Assert.Multiple(() =>
        {
            Assert.That(texts, Does.Contain("hablaba · hablabas · hablaba · hablábamos · hablaban"));
            Assert.That(texts, Does.Contain("Imperfect"));
            Assert.That(texts, Does.Not.Contain("ellos / ellas / ustedes"), "the columns show next to the lines");
            Assert.That(texts, Does.Not.Contain("hablábamos"));
        });
    }

    [AvaloniaTest]
    public void VerbEditor_Phone_OffersAnImperfectBoxForEveryPerson()
    {
        var library = TestData.Library();
        var context = new LibraryContext(library, new InMemoryStore<LearnLibrary>(library));
        var editor = new VerbEditorViewModel(context, library.Verbs[0], new EditorCallbacks(_ => { }, () => { }, () => { }));

        // Between the old threshold (420) and the new one (520): three columns would leave each box too small.
        var window = Show(new VerbEditorView { DataContext = editor }, 500);

        var boxes = window.GetVisualDescendants().OfType<TextBox>()
            .Where(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == "Imperfect")
            .ToList();
        Assert.Multiple(() =>
        {
            Assert.That(boxes.Select(b => b.Text), Is.EqualTo(new[] { "hablaba", "hablabas", "hablaba", "hablábamos", "hablaban" }));
            Assert.That(VisibleTexts(window), Does.Contain("imperfect (was, used to)"));
        });
    }
}
