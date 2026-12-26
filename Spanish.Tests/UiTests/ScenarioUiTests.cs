using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Spanish.Core;
using Spanish.ViewModels;

namespace Spanish.Tests.UiTests;

/// <summary>
/// Drives each kind of exercise through the real controls rather than through its view model, so
/// a binding that stops resolving, a template that no longer produces a box to type in, or a
/// button wired to nothing is caught here instead of on a phone. Everything here goes through the
/// app's own styles and templates, because the headless app under test is the real one.
/// </summary>
public class ScenarioUiTests
{
    private readonly List<bool> _completions = [];

    private Task OnCompleted(Scenario scenario, bool correct)
    {
        _completions.Add(correct);
        return Task.CompletedTask;
    }

    private static LearnLibrary Library() => new()
    {
        Nouns = [TestData.Ciudad(), TestData.Perro()],
        Verbs = [TestData.Hablar()],
        Adjectives = [TestData.Bajo()],
        Prepositions = [TestData.De()],
        Topics = ["city", "animals"]
    };

    /// <summary>A unit each scenario type can actually be built from.</summary>
    private static LearnUnit UnitFor(ScenarioType type) => type switch
    {
        ScenarioType.Present or ScenarioType.Preterite or ScenarioType.Gerund
            or ScenarioType.PresentEndings or ScenarioType.PreteriteEndings
            or ScenarioType.Imperfect or ScenarioType.ImperfectEndings => TestData.Hablar(),
        ScenarioType.PairWithNoun => TestData.Bajo(),
        ScenarioType.NumberToText or ScenarioType.TextToNumber => Numeral.CreateBuiltIn()[0],
        _ => TestData.Ciudad()
    };

    private ScenarioViewModel Build(ScenarioType type, Direction direction = Direction.SpanishToEnglish)
    {
        var library = Library();
        var factory = new ScenarioFactory(new FakeRandom(), library);
        return ScenarioViewModel.Create(factory.Create(UnitFor(type), type, direction), OnCompleted);
    }

    /// <summary>
    /// Puts a scenario on a window the way LearnView does, and lets layout settle. A headless
    /// window has no size of its own, and several of these views only lay their contents out once
    /// there is room for them.
    /// </summary>
    private static Window Show(ScenarioViewModel scenario)
    {
        var window = new Window
        {
            Width = 420,
            Height = 900,
            Content = new ContentControl { Content = scenario }
        };
        window.Show();
        Settle();
        return window;
    }

    private static void Settle()
    {
        Dispatcher.UIThread.RunJobs();
    }

    private static IEnumerable<T> Of<T>(Visual root) where T : Visual => root.GetVisualDescendants().OfType<T>();

    private static IEnumerable<string> Texts(Visual root) =>
        Of<TextBlock>(root).Select(t => t.Text ?? string.Empty).Where(t => t.Length > 0);

    private static bool Shows(Visual root, string text) =>
        Texts(root).Any(t => t.Contains(text, StringComparison.OrdinalIgnoreCase));

    private static TextBox Box(Visual root, int index = 0) => Of<TextBox>(root).ElementAt(index);

    /// <summary>Buttons carry either a string or a panel of TextBlocks, so both are searched.</summary>
    private static Button ButtonWith(Visual root, string text) =>
        Of<Button>(root).First(b =>
            (b.Content as string)?.Contains(text, StringComparison.OrdinalIgnoreCase) == true
            || Shows(b, text));

    /// <summary>A real click: press and release over the middle of the control.</summary>
    private static void Click(Window window, Control control)
    {
        var middle = new Point(control.Bounds.Width / 2, control.Bounds.Height / 2);
        var point = control.TranslatePoint(middle, window)
                    ?? throw new InvalidOperationException("the control is not on this window");
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Settle();
    }

    private static void TypeInto(Window window, TextBox box, string text)
    {
        box.Focus();
        Settle();
        window.KeyTextInput(text);
        Settle();
    }

    private static IEnumerable<ScenarioType> AllScenarioTypes => Enum.GetValues<ScenarioType>();

    [AvaloniaTest]
    [TestCaseSource(nameof(AllScenarioTypes))]
    public void EveryScenarioType_PutsSomethingOnScreenToAnswer(ScenarioType type)
    {
        var scenario = Build(type);

        var window = Show(scenario);

        Assert.Multiple(() =>
        {
            Assert.That(Texts(window), Is.Not.Empty, "the view rendered no text at all");
            Assert.That(Shows(window, scenario.Heading), Is.True, "the instruction is missing");
            // Something to answer with: a box to type in, or buttons to choose between.
            Assert.That(Of<TextBox>(window).Any() || Of<Button>(window).Count() > 1, Is.True,
                "there is no way to answer this exercise");
        });
    }

    [AvaloniaTest]
    public void Typed_TypingAnAnswerAndPressingEnter_ShowsTheVerdict()
    {
        var scenario = (TypedScenarioViewModel)Build(ScenarioType.Fill);
        var window = Show(scenario);

        TypeInto(window, Box(window), "city");
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Settle();

        Assert.Multiple(() =>
        {
            Assert.That(scenario.IsChecked, Is.True, "Enter did not submit");
            Assert.That(Shows(window, "Correct"), Is.True, "the verdict is not on screen");
            Assert.That(Shows(window, "Next"), Is.True, "the button did not become Next");
        });
    }

    [AvaloniaTest]
    public void Typed_AWrongAnswer_ShowsTheRightOne()
    {
        var scenario = (TypedScenarioViewModel)Build(ScenarioType.Fill);
        var window = Show(scenario);

        TypeInto(window, Box(window), "something else");
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Settle();

        Assert.Multiple(() =>
        {
            Assert.That(scenario.IsIncorrect, Is.True);
            Assert.That(Shows(window, "city"), Is.True, "the expected answer is not shown");
        });
    }

    [AvaloniaTest]
    public void Typed_DontKnow_RevealsTheAnswerWithoutTypingAnything()
    {
        var scenario = (TypedScenarioViewModel)Build(ScenarioType.Fill);
        var window = Show(scenario);

        Click(window, ButtonWith(window, "Don't know"));

        Assert.Multiple(() =>
        {
            Assert.That(scenario.IsIncorrect, Is.True);
            Assert.That(Shows(window, "city"), Is.True, "giving up did not show the answer");
        });
    }

    [AvaloniaTest]
    public void Typed_DontKnow_GoesAwayOnceTheAnswerIsOnScreen()
    {
        var scenario = (TypedScenarioViewModel)Build(ScenarioType.Fill);
        var window = Show(scenario);

        Click(window, ButtonWith(window, "Don't know"));

        Assert.That(Of<Button>(window).Any(b => b.IsVisible && (b.Content as string) == "Don't know"), Is.False);
    }

    [AvaloniaTest]
    public void Typed_TheRecapTile_IsHiddenUntilThereIsSomethingToRecap()
    {
        var scenario = (TypedScenarioViewModel)Build(ScenarioType.Fill);
        var window = Show(scenario);

        Assert.That(Shows(window, "you put"), Is.False);
    }

    [AvaloniaTest]
    public void Typed_TheRecapTile_ShowsWhatTheLastAnswerWas()
    {
        var scenario = (TypedScenarioViewModel)Build(ScenarioType.Fill);
        scenario.PreviousAnswer = new AnswerRecap(false, "la ciudad", "el ciudad");

        var window = Show(scenario);

        Assert.Multiple(() =>
        {
            Assert.That(Shows(window, "la ciudad"), Is.True);
            Assert.That(Shows(window, "you put el ciudad"), Is.True);
        });
    }

    [AvaloniaTest]
    public void Gender_PickingAnArticle_AnswersTheQuestion()
    {
        var scenario = (GenderScenarioViewModel)Build(ScenarioType.Gender);
        var window = Show(scenario);

        Click(window, ButtonWith(window, "la"));

        Assert.Multiple(() =>
        {
            Assert.That(scenario.IsChecked, Is.True, "clicking an article did not answer");
            Assert.That(scenario.IsCorrect, Is.True, "ciudad is feminine");
        });
    }

    [AvaloniaTest]
    public void Card_ClickingIt_TurnsItOver()
    {
        var scenario = (CardScenarioViewModel)Build(ScenarioType.Card);
        var window = Show(scenario);
        Assert.That(Shows(window, "ciudad"), Is.True, "precondition: the front is showing");

        Click(window, Of<Button>(window).First(b => b.Classes.Contains("card")));

        Assert.That(scenario.IsFlipped, Is.True, "the card did not flip");
    }

    [AvaloniaTest]
    public void Endings_GivesABoxForEveryForm()
    {
        var scenario = (EndingsScenarioViewModel)Build(ScenarioType.PresentEndings);
        var window = Show(scenario);

        Assert.That(Of<TextBox>(window).Count(), Is.EqualTo(scenario.Rows.Count),
            "every ending needs somewhere to type it");
    }

    [AvaloniaTest]
    public void TheScenarioTypesCoveredHere_AreAllOfThem()
    {
        // Guards the case above: a new ScenarioType should fail here rather than quietly go untested.
        Assert.That(AllScenarioTypes.Count(), Is.EqualTo(14));
    }
}
