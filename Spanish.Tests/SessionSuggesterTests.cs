using Spanish.Core;

namespace Spanish.Tests;

public class SessionSuggesterTests
{
    private readonly DateTime _now = new FakeClock().Now;

    /// <summary>The library's nouns and verb with no numerals new-word noise: the budget is zero unless a test says otherwise.</summary>
    private static readonly SessionSettings ReviewOnly = new() { NewWordsPerDay = 0 };

    [Test]
    public void Suggest_NullArguments_Throw()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => SessionSuggester.Suggest(null!, new SessionSettings(), _now), Throws.ArgumentNullException);
            Assert.That(() => SessionSuggester.Suggest(new LearnLibrary(), null!, _now), Throws.ArgumentNullException);
        });
    }

    [Test]
    public void Suggest_NothingPracticedAndNoNewWordsAllowed_SuggestsNothing()
    {
        Assert.That(SessionSuggester.Suggest(TestData.Library(), ReviewOnly, _now), Is.Empty);
    }

    [Test]
    public void Suggest_FreshLibrary_OffersAsManyNewWordsAsTheDayAllows()
    {
        // ciudad, perro, hablar and eight built-in numerals: eleven new words against a limit of ten.
        var suggestions = SessionSuggester.Suggest(TestData.Library(), new SessionSettings(), _now);

        Assert.That(suggestions, Has.Count.EqualTo(1));
        var fresh = suggestions[0];
        Assert.Multiple(() =>
        {
            Assert.That(fresh.Kind, Is.EqualTo(SuggestionKind.New));
            Assert.That(fresh.Title, Is.EqualTo("New words"));
            Assert.That(fresh.Detail, Is.EqualTo("Meet 10 new words"));
            Assert.That(fresh.WordCount, Is.EqualTo(10));
            Assert.That(fresh.Focus, Is.EqualTo(SessionFocus.New));
        });
    }

    [Test]
    public void Suggest_OneNewWordLeft_SaysSoInTheSingular()
    {
        var library = new LearnLibrary { Nouns = [TestData.Perro()] };
        var settings = new SessionSettings { IncludeNumerals = false, NumeralScenarioTypes = [] };

        // Numerals are always included by a suggestion, so they have to be met already to leave perro alone.
        foreach (var numeral in library.Numerals)
        {
            numeral.RecordAnswer(ScenarioType.NumberToText, true, _now.AddDays(-1).AddHours(-1));
            numeral.RecordAnswer(ScenarioType.TextToNumber, true, _now.AddDays(-1).AddHours(-1));
        }

        var fresh = SessionSuggester.Suggest(library, settings, _now).Single(s => s.Kind == SuggestionKind.New);

        Assert.That(fresh.Detail, Is.EqualTo("Meet 1 new word"));
    }

    [Test]
    public void Suggest_ReachesAcrossWordTypesAndTopics_ButKeepsTheUsersWayOfPractising()
    {
        var library = TestData.Library();
        library.Nouns[0].RecordAnswer(ScenarioType.Card, true, _now.AddDays(-2));
        var settings = ReviewOnly with
        {
            IncludeNouns = false,
            IncludeNumerals = false,
            Topics = ["animals"],
            Direction = Direction.EnglishToSpanish,
            Order = SessionOrder.Random
        };

        var due = SessionSuggester.Suggest(library, settings, _now).Single(s => s.Kind == SuggestionKind.Due);

        Assert.Multiple(() =>
        {
            Assert.That(due.Settings.IncludeNouns, Is.True);
            Assert.That(due.Settings.IncludeNumerals, Is.True);
            Assert.That(due.Settings.Topics, Is.Empty);
            Assert.That(due.Settings.Direction, Is.EqualTo(Direction.EnglishToSpanish));
            Assert.That(due.Settings.Order, Is.EqualTo(SessionOrder.Random));
            Assert.That(due.Detail, Is.EqualTo("1 word ready to review"));
            Assert.That(due.Focus, Is.EqualTo(SessionFocus.Due));
        });
    }

    [Test]
    public void Suggest_EverythingAvailable_ListsDueThenTopicThenWeakThenNew()
    {
        var library = TestData.Library();
        library.Nouns[0].RecordAnswer(ScenarioType.Card, true, _now.AddDays(-2)); // ciudad: due
        library.Nouns[1].RecordAnswer(ScenarioType.Card, false, _now.AddMinutes(-5)); // perro: weak, not due yet

        var suggestions = SessionSuggester.Suggest(library, new SessionSettings(), _now);

        Assert.Multiple(() =>
        {
            Assert.That(suggestions.Select(s => s.Kind), Is.EqualTo(new[]
            {
                SuggestionKind.Due, SuggestionKind.Topic, SuggestionKind.Weak, SuggestionKind.New
            }));
            Assert.That(suggestions[2].Detail, Is.EqualTo("1 word you often miss"));
            Assert.That(suggestions[2].Focus, Is.EqualTo(SessionFocus.Weak));
        });
    }

    [Test]
    public void Suggest_SeveralDueWords_CountsWordsNotExercises()
    {
        var library = TestData.Library();
        library.Nouns[0].RecordAnswer(ScenarioType.Card, true, _now.AddDays(-2));
        library.Nouns[0].RecordAnswer(ScenarioType.Fill, true, _now.AddDays(-2));
        library.Verbs[0].RecordAnswer(ScenarioType.Card, true, _now.AddDays(-2));

        var due = SessionSuggester.Suggest(library, ReviewOnly, _now).Single(s => s.Kind == SuggestionKind.Due);

        Assert.Multiple(() =>
        {
            Assert.That(due.WordCount, Is.EqualTo(2));
            Assert.That(due.Detail, Is.EqualTo("2 words ready to review"));
        });
    }

    [Test]
    public void Suggest_Topic_PicksTheOneWithTheMostDueWords_AndLeavesNumeralsOut()
    {
        var library = TestData.Library();
        // city: ciudad and hablar, both due, practiced recently. animals: perro, due, practiced long ago.
        library.Nouns[0].RecordAnswer(ScenarioType.Card, true, _now.AddDays(-2));
        library.Verbs[0].RecordAnswer(ScenarioType.Card, true, _now.AddDays(-2));
        library.Nouns[1].RecordAnswer(ScenarioType.Card, true, _now.AddDays(-9));
        // A due numeral: the topic filter would let it into every topic if numerals were not left out.
        library.Numerals[0].RecordAnswer(ScenarioType.NumberToText, true, _now.AddDays(-2));

        var topic = SessionSuggester.Suggest(library, ReviewOnly, _now).Single(s => s.Kind == SuggestionKind.Topic);

        Assert.Multiple(() =>
        {
            Assert.That(topic.Title, Is.EqualTo("city"));
            Assert.That(topic.Detail, Is.EqualTo("2 words due in this topic"));
            Assert.That(topic.WordCount, Is.EqualTo(2));
            Assert.That(topic.Settings.Topics, Is.EqualTo(new[] { "city" }));
            Assert.That(topic.Settings.IncludeNumerals, Is.False);
            Assert.That(topic.Focus, Is.EqualTo(SessionFocus.Due));
        });
    }

    [Test]
    public void Suggest_Topic_OnATie_PicksTheOneLeftAloneLongest()
    {
        var library = TestData.Library();
        library.Nouns[0].RecordAnswer(ScenarioType.Card, true, _now.AddDays(-2)); // city
        library.Nouns[1].RecordAnswer(ScenarioType.Card, true, _now.AddDays(-5)); // animals, older

        var topic = SessionSuggester.Suggest(library, ReviewOnly, _now).Single(s => s.Kind == SuggestionKind.Topic);

        Assert.That(topic.Title, Is.EqualTo("animals"));
    }

    [Test]
    public void Suggest_DueWordsWithoutATopic_OfferNoTopic()
    {
        var library = new LearnLibrary { Nouns = [TestData.Mujer()], Topics = ["city"] };
        library.Nouns[0].RecordAnswer(ScenarioType.Card, true, _now.AddDays(-2));

        var kinds = SessionSuggester.Suggest(library, ReviewOnly, _now).Select(s => s.Kind);

        Assert.That(kinds, Is.EqualTo(new[] { SuggestionKind.Due }));
    }

    [TestCase(1, "word", "1 word")]
    [TestCase(0, "word", "0 words")]
    [TestCase(3, "new word", "3 new words")]
    public void Words_PluralisesByCount(int count, string noun, string expected)
    {
        Assert.That(SessionSuggester.Words(count, noun), Is.EqualTo(expected));
    }
}
