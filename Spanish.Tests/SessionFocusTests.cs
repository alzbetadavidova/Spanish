using Spanish.Core;

namespace Spanish.Tests;

public class SessionFocusTests
{
    private readonly FakeClock _clock = new();
    private static readonly IReadOnlySet<string> NoRules = new HashSet<string>();

    private static readonly SessionSettings GenderOnly = new()
    {
        IncludeVerbs = false,
        IncludeAdjectives = false,
        IncludePrepositions = false,
        IncludeNumerals = false,
        NounScenarioTypes = [ScenarioType.Gender]
    };

    private static readonly SessionSettings NounsOnly = GenderOnly with
    {
        NounScenarioTypes = [ScenarioType.Card, ScenarioType.Fill, ScenarioType.Gender]
    };

    private static string Describe(IEnumerable<Exercise> exercises) =>
        string.Join(", ", exercises.Select(e => $"{e.Unit.BaseValue}:{e.Type}"));

    private LearnSession CreateSession(LearnLibrary library, SessionSettings settings, SessionFocus focus) =>
        new(library, settings, new ScenarioFactory(new FakeRandom(), library), new FakeRandom(), _clock, focus);

    [Test]
    public void Select_NullExercises_Throws()
    {
        Assert.That(() => SessionFocusRules.Select(null!, SessionFocus.Due, _clock.Now, 10, NoRules), Throws.ArgumentNullException);
        Assert.That(() => SessionFocusRules.Select([], SessionFocus.Due, _clock.Now, 10, null!),
            Throws.ArgumentNullException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("knownRules"));
    }

    [Test]
    public void Select_None_KeepsEverything()
    {
        var exercises = LearnSession.GetExercises(TestData.Library(), NounsOnly);

        Assert.That(SessionFocusRules.Select(exercises, SessionFocus.None, _clock.Now, 0, NoRules), Is.SameAs(exercises));
    }

    [Test]
    public void Select_Due_TakesOnlyExercisesWhoseReviewDateHasArrived()
    {
        var library = TestData.Library();
        var ciudad = library.Nouns[0];
        var perro = library.Nouns[1];
        ciudad.RecordAnswer(ScenarioType.Card, true, _clock.Now.AddDays(-2)); // due a day ago
        perro.RecordAnswer(ScenarioType.Card, true, _clock.Now.AddHours(-1)); // due tomorrow
        var exercises = LearnSession.GetExercises(library, NounsOnly);

        var due = SessionFocusRules.Select(exercises, SessionFocus.Due, _clock.Now, 0, NoRules);

        Assert.That(Describe(due), Is.EqualTo("ciudad:Card"), "another scenario of the same word is not due");
    }

    [Test]
    public void Select_Weak_TakesEveryExerciseOfWordsMissedMoreThanHalfTheTime()
    {
        var library = TestData.Library();
        var ciudad = library.Nouns[0];
        var perro = library.Nouns[1];
        library.Nouns.Add(TestData.Mujer()); // never answered
        ciudad.RecordAnswer(ScenarioType.Card, true, _clock.Now);
        perro.RecordAnswer(ScenarioType.Card, false, _clock.Now);
        var exercises = LearnSession.GetExercises(library, NounsOnly);

        var weak = SessionFocusRules.Select(exercises, SessionFocus.Weak, _clock.Now, 0, NoRules);

        Assert.That(Describe(weak), Is.EqualTo("perro:Card, perro:Fill, perro:Gender"),
            "a word never answered has no index, so it is new rather than weak");
    }

    [Test]
    public void Select_Weak_ExactlyHalfRight_IsNotWeak()
    {
        var library = TestData.Library();
        var perro = library.Nouns[1];
        perro.RecordAnswer(ScenarioType.Card, false, _clock.Now);
        perro.RecordAnswer(ScenarioType.Card, true, _clock.Now);
        var exercises = LearnSession.GetExercises(library, NounsOnly);

        Assert.That(SessionFocusRules.Select(exercises, SessionFocus.Weak, _clock.Now, 0, NoRules), Is.Empty);
    }

    [Test]
    public void Select_New_TakesAllExercisesOfTheFirstNewWordsTheBudgetAllows()
    {
        var library = TestData.Library();
        library.Nouns.Add(TestData.Mujer());
        library.Nouns[0].RecordAnswer(ScenarioType.Card, true, _clock.Now); // ciudad is no longer new
        var exercises = LearnSession.GetExercises(library, NounsOnly);

        var fresh = SessionFocusRules.Select(exercises, SessionFocus.New, _clock.Now, 1, NoRules);

        Assert.That(Describe(fresh), Is.EqualTo("perro:Card, perro:Fill, perro:Gender"));
    }

    [TestCase(0)]
    [TestCase(-3)]
    public void Select_New_NoBudget_TakesNothing(int budget)
    {
        var exercises = LearnSession.GetExercises(TestData.Library(), NounsOnly);

        Assert.That(SessionFocusRules.Select(exercises, SessionFocus.New, _clock.Now, budget, NoRules), Is.Empty);
    }

    [Test]
    public void NewWordBudget_NullArguments_Throw()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => LearnSession.NewWordBudget(null!, new SessionSettings(), _clock.Now), Throws.ArgumentNullException);
            Assert.That(() => LearnSession.NewWordBudget(new LearnLibrary(), null!, _clock.Now), Throws.ArgumentNullException);
        });
    }

    [Test]
    public void NewWordBudget_CountsWordsMetTodayAgainstTheLimit()
    {
        var library = TestData.Library();
        library.Nouns[0].RecordAnswer(ScenarioType.Card, true, _clock.Now);
        library.Nouns[1].RecordAnswer(ScenarioType.Card, true, _clock.Now.AddDays(-1));

        Assert.Multiple(() =>
        {
            Assert.That(LearnSession.NewWordBudget(library, new SessionSettings { NewWordsPerDay = 5 }, _clock.Now), Is.EqualTo(4));
            Assert.That(LearnSession.NewWordBudget(library, new SessionSettings { NewWordsPerDay = 1 }, _clock.Now), Is.Zero);
            Assert.That(LearnSession.NewWordBudget(library, new SessionSettings { NewWordsPerDay = null }, _clock.Now), Is.EqualTo(int.MaxValue));
        });
    }

    [Test]
    public void Session_IsUnfocusedUnlessAsked()
    {
        var library = TestData.Library();
        var session = new LearnSession(library, GenderOnly, new ScenarioFactory(new FakeRandom(), library), new FakeRandom(), _clock);

        Assert.That(session.Focus, Is.EqualTo(SessionFocus.None));
    }

    [Test]
    public void FocusedSession_AsksOnlyWhatQualified_AndEndsOnceItIsAnsweredRight()
    {
        var library = TestData.Library();
        var ciudad = library.Nouns[0];
        ciudad.RecordAnswer(ScenarioType.Gender, true, _clock.Now.AddDays(-2));
        var session = CreateSession(library, GenderOnly, SessionFocus.Due);

        var first = session.Next()!;
        session.Record(first, correct: true);

        Assert.Multiple(() =>
        {
            Assert.That(session.Focus, Is.EqualTo(SessionFocus.Due));
            Assert.That(first.Unit, Is.SameAs(ciudad), "perro is not due, so it is not asked");
            Assert.That(session.Next(), Is.Null);
        });
    }

    [Test]
    public void FocusedSession_KeepsAnExerciseAnsweredWrong()
    {
        var library = TestData.Library();
        var ciudad = library.Nouns[0];
        ciudad.RecordAnswer(ScenarioType.Gender, true, _clock.Now.AddDays(-2));
        var session = CreateSession(library, GenderOnly, SessionFocus.Due);

        session.Record(session.Next()!, correct: false);

        Assert.That(session.Next()?.Unit, Is.SameAs(ciudad),
            "a miss pushes the word's due date out by minutes, but it stays in the session until it is got right");
    }

    [Test]
    public void FocusedSession_IsFixedWhenItStarts()
    {
        var library = TestData.Library();
        var session = CreateSession(library, GenderOnly with { NewWordsPerDay = 1 }, SessionFocus.New);
        library.Nouns.Insert(0, TestData.Mujer());

        var first = session.Next()!;
        session.Record(first, correct: true);

        Assert.Multiple(() =>
        {
            Assert.That(first.Unit.BaseValue, Is.EqualTo("ciudad"), "a word added later does not join the session");
            Assert.That(session.Next(), Is.Null, "the day's budget allowed one new word");
        });
    }
}
