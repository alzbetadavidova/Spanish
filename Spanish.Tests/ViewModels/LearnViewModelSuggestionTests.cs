using Spanish.Core;
using Spanish.ViewModels;

namespace Spanish.Tests.ViewModels;

public class LearnViewModelSuggestionTests
{
    private static readonly DateTime Now = new FakeClock().Now;

    private static readonly SessionSettings GenderOnly = new()
    {
        IncludeVerbs = false,
        IncludeAdjectives = false,
        IncludePrepositions = false,
        IncludeNumerals = false,
        NounScenarioTypes = [ScenarioType.Gender],
        NewWordsPerDay = 0
    };

    private LearnLibrary _library = null!;
    private InMemoryStore<SessionSettings> _settingsStore = null!;
    private LibraryContext _context = null!;

    [SetUp]
    public void Setup()
    {
        _library = TestData.Library();
        _settingsStore = new InMemoryStore<SessionSettings>(GenderOnly);
        _context = new LibraryContext(_library, new InMemoryStore<LearnLibrary>(_library));
        // ciudad (city) is due for its gender; nothing else has been seen.
        _library.Nouns[0].RecordAnswer(ScenarioType.Gender, true, Now.AddDays(-2));
    }

    private LearnViewModel Create(SessionSettings? settings = null) =>
        new(_context, _settingsStore, settings ?? GenderOnly, new FakeRandom(), new FakeClock(),
            TestAppearance.Create(), TestReminder.Create());

    private static SessionSuggestion Find(LearnViewModel learn, SuggestionKind kind)
    {
        learn.OpenSuggestionsCommand.Execute(null);
        return learn.Suggestions.Single(s => s.Kind == kind);
    }

    /// <summary>Answers the gender question shown, right.</summary>
    private static async Task AnswerRightAsync(LearnViewModel learn)
    {
        var gender = (GenderScenarioViewModel)learn.CurrentScenario!;
        gender.ChooseCommand.Execute(((Noun)gender.Scenario.Unit).SingularArticle);
        await gender.SubmitCommand.ExecuteAsync(null);
    }

    /// <summary>Answers the gender question shown, wrong.</summary>
    private static async Task AnswerWrongAsync(LearnViewModel learn)
    {
        var gender = (GenderScenarioViewModel)learn.CurrentScenario!;
        gender.ChooseCommand.Execute(((Noun)gender.Scenario.Unit).SingularArticle == Article.La ? Article.El : Article.La);
        await gender.SubmitCommand.ExecuteAsync(null);
    }

    [Test]
    public void OpeningSuggestions_WorksThemOutAndClosesTheSettingsPane()
    {
        var learn = Create();
        learn.OpenSettingsCommand.Execute(null);

        learn.OpenSuggestionsCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(learn.IsSuggestionsOpen, Is.True);
            Assert.That(learn.IsSettingsOpen, Is.False);
            Assert.That(learn.Suggestions.Select(s => s.Kind), Is.EqualTo(new[] { SuggestionKind.Due, SuggestionKind.Topic }));
            Assert.That(learn.HasNoSuggestions, Is.False);
        });
    }

    [Test]
    public void OpeningSettings_ClosesTheSuggestionsPane()
    {
        var learn = Create();
        learn.OpenSuggestionsCommand.Execute(null);

        learn.OpenSettingsCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(learn.IsSuggestionsOpen, Is.False);
            Assert.That(learn.IsSettingsOpen, Is.True);
        });
    }

    [Test]
    public void ClosingSuggestions_ClosesThePane()
    {
        var learn = Create();
        learn.OpenSuggestionsCommand.Execute(null);

        learn.CloseSuggestionsCommand.Execute(null);

        Assert.That(learn.IsSuggestionsOpen, Is.False);
    }

    [Test]
    public void NothingToSuggest_SaysSo()
    {
        _library.Nouns[0].Progress.Clear();
        var learn = Create();

        learn.OpenSuggestionsCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(learn.Suggestions, Is.Empty);
            Assert.That(learn.HasNoSuggestions, Is.True);
        });
    }

    [Test]
    public void StartingASuggestion_RunsItWithoutTouchingTheSavedSettings()
    {
        var learn = Create();
        var due = Find(learn, SuggestionKind.Due);

        learn.StartSuggestionCommand.Execute(due);

        Assert.Multiple(() =>
        {
            Assert.That(learn.ActiveSuggestion, Is.SameAs(due));
            Assert.That(learn.IsSuggestionsOpen, Is.False);
            Assert.That(learn.CurrentScenario!.Scenario.Unit.BaseValue, Is.EqualTo("ciudad"));
            Assert.That(learn.SummaryChips, Is.EqualTo(new[] { "Suggested: Due for review" }));
            Assert.That(learn.ProgressText, Is.EqualTo("0 answered · 0 correct"));
            Assert.That(learn.IsNothingToPractice, Is.False, "a question is showing");
            Assert.That(learn.IsSuggestionDone, Is.False, "a question is showing");
            Assert.That(_settingsStore.SaveCount, Is.Zero);
        });
    }

    [Test]
    public void StartingASuggestion_Null_Throws()
    {
        var learn = Create();

        Assert.That(() => learn.StartSuggestionCommand.Execute(null), Throws.ArgumentNullException);
    }

    [Test]
    public async Task FinishingASuggestion_SaysAllDone_AndStillSavesNoSettings()
    {
        var learn = Create();
        learn.StartSuggestionCommand.Execute(Find(learn, SuggestionKind.Due));

        await AnswerRightAsync(learn);

        Assert.Multiple(() =>
        {
            Assert.That(learn.IsEmpty, Is.True);
            Assert.That(learn.IsSuggestionDone, Is.True);
            Assert.That(learn.IsNothingToPractice, Is.False, "a finished suggestion is not the user's settings matching nothing");
            Assert.That(_settingsStore.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task GoingBack_ReturnsToTheUsersOwnSession()
    {
        var learn = Create();
        learn.StartSuggestionCommand.Execute(Find(learn, SuggestionKind.Due));
        await AnswerRightAsync(learn);

        learn.BackToSessionCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(learn.ActiveSuggestion, Is.Null);
            Assert.That(learn.CurrentScenario, Is.Not.Null);
            Assert.That(learn.IsSuggestionDone, Is.False);
            Assert.That(learn.LastAnswer, Is.Null, "the recap belonged to the suggested session");
            Assert.That(learn.SummaryChips, Is.EqualTo(new[] { "Nouns", "All topics", "Least learned first" }));
        });
    }

    [Test]
    public void OwnSettingsMatchingNothing_IsNotADoneSuggestion()
    {
        var learn = Create(GenderOnly with { IncludeNouns = false });

        Assert.Multiple(() =>
        {
            Assert.That(learn.IsNothingToPractice, Is.True);
            Assert.That(learn.IsSuggestionDone, Is.False);
        });
    }

    [Test]
    public void OpeningSettingsDuringASuggestion_ShowsTheUsersOwnSettings()
    {
        var learn = Create();
        learn.StartSuggestionCommand.Execute(Find(learn, SuggestionKind.Due));

        learn.OpenSettingsCommand.Execute(null);

        Assert.That(learn.Settings.IncludeVerbs, Is.False, "the suggestion included verbs; the user's settings do not");
    }

    [Test]
    public async Task StartingASessionFromSettings_EndsTheSuggestion()
    {
        var learn = Create();
        learn.StartSuggestionCommand.Execute(Find(learn, SuggestionKind.Due));
        learn.OpenSettingsCommand.Execute(null);

        await learn.StartSessionCommand.ExecuteAsync(null);

        Assert.Multiple(() =>
        {
            Assert.That(learn.ActiveSuggestion, Is.Null);
            Assert.That(_settingsStore.SaveCount, Is.EqualTo(1));
        });
    }

    [Test]
    public void RenamingATopicDuringASuggestion_FollowsItInTheSavedSettings()
    {
        var learn = Create(GenderOnly with { Topics = ["city"] });
        learn.StartSuggestionCommand.Execute(Find(learn, SuggestionKind.Topic));

        _context.RenameTopic("city", "town");
        learn.BackToSessionCommand.Execute(null);

        Assert.That(learn.SummaryChips, Does.Contain("Topics: town"));
    }

    [Test]
    public async Task DeletingTheSuggestedTopic_MovesTheSuggestedSessionOn()
    {
        var learn = Create();
        learn.StartSuggestionCommand.Execute(Find(learn, SuggestionKind.Topic));
        var before = learn.CurrentScenario;

        _library.RemoveTopic("city");
        await _context.SaveAsync();

        Assert.Multiple(() =>
        {
            Assert.That(learn.CurrentScenario, Is.Not.SameAs(before));
            Assert.That(learn.CurrentScenario!.Scenario.Unit.BaseValue, Is.EqualTo("ciudad"),
                "the session was fixed when it started, so losing its topic does not widen it");
            Assert.That(learn.SummaryChips, Is.EqualTo(new[] { "Suggested: city" }));
        });
    }

    [Test]
    public async Task DeletingATopicOnlyTheSavedSettingsUse_LeavesTheSuggestedSessionAlone()
    {
        var learn = Create(GenderOnly with { Topics = ["animals"] });
        learn.StartSuggestionCommand.Execute(Find(learn, SuggestionKind.Due));
        var before = learn.CurrentScenario;

        _library.RemoveTopic("animals");
        await _context.SaveAsync();

        Assert.Multiple(() =>
        {
            Assert.That(learn.CurrentScenario, Is.SameAs(before));
            // The suggestion's settings have no topics either, so check what only the user's have.
            Assert.That(_settingsStore.Value.Topics, Is.Empty, "the saved settings still follow the library");
            Assert.That(_settingsStore.Value.IncludeVerbs, Is.False, "the user's own settings were saved, not the suggestion's");
            Assert.That(_settingsStore.Value.IncludeNumerals, Is.False);
            Assert.That(_settingsStore.Value.NounScenarioTypes, Is.EqualTo(new[] { ScenarioType.Gender }));
        });
    }

    [Test]
    public async Task RenamingTheSuggestedTopic_KeepsTheSuggestedSessionGoing()
    {
        var learn = Create();
        learn.StartSuggestionCommand.Execute(Find(learn, SuggestionKind.Topic));

        _context.RenameTopic("city", "town");
        await AnswerWrongAsync(learn);

        Assert.Multiple(() =>
        {
            Assert.That(learn.CurrentScenario?.Scenario.Unit.BaseValue, Is.EqualTo("ciudad"),
                "the running session follows the rename, so it still matches its words");
            Assert.That(learn.IsSuggestionDone, Is.False);
            Assert.That(learn.SummaryChips, Is.EqualTo(new[] { "Suggested: town" }));
        });
    }

    [Test]
    public void RenamingAnotherTopic_LeavesTheSuggestionsNameAlone()
    {
        var learn = Create();
        var topic = Find(learn, SuggestionKind.Topic);
        learn.StartSuggestionCommand.Execute(topic);

        _context.RenameTopic("animals", "pets");

        Assert.That(learn.ActiveSuggestion, Is.SameAs(topic));
    }

    [Test]
    public void RenamingATopicDuringANonTopicSuggestion_LeavesItsNameAlone()
    {
        var learn = Create();
        var due = Find(learn, SuggestionKind.Due);
        learn.StartSuggestionCommand.Execute(due);

        _context.RenameTopic("city", "town");

        Assert.Multiple(() =>
        {
            Assert.That(learn.ActiveSuggestion, Is.SameAs(due));
            Assert.That(learn.SummaryChips, Is.EqualTo(new[] { "Suggested: Due for review" }));
        });
    }

    [Test]
    public async Task OpeningSuggestionsAgain_WorksThemOutAfresh()
    {
        var learn = Create();
        learn.OpenSuggestionsCommand.Execute(null);
        learn.StartSuggestionCommand.Execute(learn.Suggestions[0]);
        await AnswerRightAsync(learn); // ciudad is no longer due

        learn.OpenSuggestionsCommand.Execute(null);

        Assert.That(learn.Suggestions, Is.Empty);
    }

    [Test]
    public void IsSuggestionActive_FollowsTheRunningSession()
    {
        var learn = Create();
        Assert.That(learn.IsSuggestionActive, Is.False);

        learn.StartSuggestionCommand.Execute(Find(learn, SuggestionKind.Due));
        Assert.That(learn.IsSuggestionActive, Is.True);

        learn.BackToSessionCommand.Execute(null);
        Assert.That(learn.IsSuggestionActive, Is.False);
    }

    [TestCase(true, false, true, false, false)]
    [TestCase(false, true, true, false, false)]
    [TestCase(true, true, true, false, true)]
    [TestCase(false, false, false, false, false)]
    public void CloseOpenPane_ClosesSuggestionsFirst_AndSaysWhetherBackWasUsed(
        bool suggestionsOpen, bool settingsOpen, bool used, bool suggestionsAfter, bool settingsAfter)
    {
        var learn = Create();
        learn.IsSuggestionsOpen = suggestionsOpen;
        learn.IsSettingsOpen = settingsOpen;

        var handled = learn.CloseOpenPane();

        Assert.Multiple(() =>
        {
            Assert.That(handled, Is.EqualTo(used));
            Assert.That(learn.IsSuggestionsOpen, Is.EqualTo(suggestionsAfter));
            Assert.That(learn.IsSettingsOpen, Is.EqualTo(settingsAfter));
        });
    }

    [Test]
    public void OpeningSettings_LooksAgainAtWhetherRemindersAreBlocked()
    {
        var scheduler = new FakeReminderScheduler { CanNotify = false };
        var reminder = TestReminder.Create(scheduler, new AppPreferences { RemindersEnabled = true });
        var learn = new LearnViewModel(_context, _settingsStore, GenderOnly, new FakeRandom(), new FakeClock(),
            TestAppearance.Create(), reminder);
        Assert.That(reminder.BlockedMessage, Is.Not.Null);

        scheduler.CanNotify = true; // allowed again in system settings
        learn.OpenSettingsCommand.Execute(null);

        Assert.That(reminder.BlockedMessage, Is.Null);
    }
}
