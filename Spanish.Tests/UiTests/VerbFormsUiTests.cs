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

    [TestCase(540)] // the endings exercise at its widest
    [TestCase(700)]
    [AvaloniaTest]
    public void FormsTable_Wide_ShowsAColumnPerTense(double width)
    {
        var window = Show(Table(), width);

        var texts = VisibleTexts(window);
        Assert.Multiple(() =>
        {
            Assert.That(texts, Does.Contain("ellos / ellas / ustedes"));
            Assert.That(texts, Does.Contain("hablábamos"));
            Assert.That(texts, Does.Contain("Imperfect"));
            Assert.That(texts.Any(t => t.Contains(VerbFormsTableViewModel.Separator)), Is.False, "the narrow lines show next to the columns");
        });
    }

    [TestCase(360)] // a phone
    [TestCase(414)] // the typed exercise's card, which is never wider
    [TestCase(480)] // too narrow for "preguntábamos" in a column
    [AvaloniaTest]
    public void FormsTable_Narrow_ShowsATenseToALine(double width)
    {
        var window = Show(Table(), width);

        var texts = VisibleTexts(window);
        Assert.Multiple(() =>
        {
            Assert.That(texts, Does.Contain(string.Join(VerbFormsTableViewModel.Separator, "hablaba", "hablabas", "hablaba", "hablábamos", "hablaban")));
            Assert.That(texts, Does.Contain("Imperfect"));
            Assert.That(texts, Does.Not.Contain("ellos / ellas / ustedes"), "the columns show next to the lines");
            Assert.That(texts, Does.Not.Contain("hablábamos"));
        });
    }

    private static Window ShowEditor(double width)
    {
        var library = TestData.Library();
        var context = new LibraryContext(library, new InMemoryStore<LearnLibrary>(library));
        var editor = new VerbEditorViewModel(context, library.Verbs[0], new EditorCallbacks(_ => { }, () => { }, () => { }));
        return Show(new VerbEditorView { DataContext = editor }, width);
    }

    private static List<string?> ImperfectBoxes(Visual root) =>
        root.GetVisualDescendants().OfType<TextBox>()
            .Where(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == "Imperfect")
            .Select(b => b.Text)
            .ToList();

    private static readonly string[] Hablaba = ["hablaba", "hablabas", "hablaba", "hablábamos", "hablaban"];

    [AvaloniaTest]
    public void VerbEditor_Phone_OffersAnImperfectBoxForEveryPerson()
    {
        // Below the editor's 520px threshold, where three columns would leave each box too small.
        var window = ShowEditor(500);

        Assert.Multiple(() =>
        {
            Assert.That(ImperfectBoxes(window), Is.EqualTo(Hablaba));
            Assert.That(VisibleTexts(window), Does.Contain("imperfect (was, used to)"));
        });
    }

    [AvaloniaTest]
    public void VerbEditor_Wide_OffersAnImperfectColumn()
    {
        var window = ShowEditor(700);

        var texts = VisibleTexts(window);
        Assert.Multiple(() =>
        {
            Assert.That(ImperfectBoxes(window), Is.EqualTo(Hablaba));
            Assert.That(texts, Does.Contain("Imperfect"));
            Assert.That(texts, Does.Not.Contain("imperfect (was, used to)"));
        });
    }
}
