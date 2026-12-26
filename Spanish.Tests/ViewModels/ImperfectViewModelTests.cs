using Spanish.Core;
using Spanish.ViewModels;

namespace Spanish.Tests.ViewModels;

/// <summary>The imperfect in the verb editor, the session settings and the app's start.</summary>
public class ImperfectViewModelTests
{
    private LearnLibrary _library = null!;
    private LibraryContext _context = null!;
    private EditorCallbacks _callbacks = null!;

    [SetUp]
    public void Setup()
    {
        _library = TestData.Library();
        _context = new LibraryContext(_library, new InMemoryStore<LearnLibrary>(_library));
        _callbacks = new EditorCallbacks(_ => { }, () => { }, () => { });
    }

    [TestCase(ScenarioType.Imperfect, "Imperfect")]
    [TestCase(ScenarioType.ImperfectEndings, "Imperfect endings")]
    public void DisplayName_ImperfectScenarios(ScenarioType type, string expected)
    {
        Assert.That(DisplayNames.Scenario(type), Is.EqualTo(expected));
    }

    [Test]
    public void VerbEditor_ExistingVerb_LoadsTheImperfectAndPadsAShortArray()
    {
        var verb = _library.Verbs[0];
        verb.ImperfectConjugations = ["hablaba"];

        var editor = new VerbEditorViewModel(_context, verb, _callbacks);

        Assert.Multiple(() =>
        {
            Assert.That(editor.Conjugations[0].Imperfect, Is.EqualTo("hablaba"));
            Assert.That(editor.Conjugations[4].Imperfect, Is.Empty);
        });
    }

    [Test]
    public void VerbEditor_NewVerb_StartsWithAnEmptyImperfect()
    {
        var editor = new VerbEditorViewModel(_context, null, _callbacks);

        Assert.That(editor.Conjugations.Select(c => c.Imperfect), Is.All.Empty);
    }

    [Test]
    public async Task VerbEditor_SaveValid_StoresTheTrimmedImperfect()
    {
        var editor = new VerbEditorViewModel(_context, null, _callbacks);
        editor.Spanish = "comer";
        editor.English = "to eat";
        string[] imperfect = ["comía", "comías", "comía", "comíamos", "comían"];
        for (var i = 0; i < imperfect.Length; i++)
        {
            editor.Conjugations[i].Imperfect = $" {imperfect[i]} ";
        }

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Multiple(() =>
        {
            Assert.That(editor.ConjugationError, Is.Null);
            Assert.That(_library.Verbs.Single(v => v.BaseValue == "comer").ImperfectConjugations, Is.EqualTo(imperfect));
        });
    }

    [Test]
    public async Task VerbEditor_SavePartialImperfect_ShowsTheError()
    {
        var editor = new VerbEditorViewModel(_context, null, _callbacks);
        editor.Spanish = "comer";
        editor.English = "to eat";
        editor.Conjugations[0].Imperfect = "comía";

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.That(editor.ConjugationError, Is.EqualTo("Fill in all 5 imperfect forms or leave them all empty."));
    }

    [Test]
    public void SettingsViewModel_ToSettings_MarksTheNewScenariosAsOffered()
    {
        var vm = new SessionSettingsViewModel(_library, new SessionSettings(), TestAppearance.Create(), TestReminder.Create());
        vm.VerbScenarios.Single(s => s.Value == ScenarioType.Imperfect).IsSelected = false;

        var settings = vm.ToSettings();

        Assert.Multiple(() =>
        {
            Assert.That(settings.ScenariosVersion, Is.EqualTo(SessionSettings.CurrentScenariosVersion));
            // Turned off here, so it stays off on the next start.
            Assert.That(settings.Upgraded().VerbScenarioTypes, Does.Not.Contain(ScenarioType.Imperfect));
        });
    }

    [Test]
    public async Task MainWindow_SettingsSavedBeforeTheImperfect_OfferItInTheSession()
    {
        var settingsStore = new InMemoryStore<SessionSettings>(
            new SessionSettings { VerbScenarioTypes = [ScenarioType.Card, ScenarioType.Present] });
        var vm = new MainWindowViewModel(new InMemoryStore<LearnLibrary>(_library), settingsStore,
            new InMemoryStore<AppPreferences>(new AppPreferences()), new FakeThemeHost(), new FakeReminderScheduler(),
            new SuggestionRequests(), new FakeRandom(), new FakeClock());

        await vm.InitializeAsync();

        var learn = (LearnViewModel)vm.NavItems[0].Page;
        Assert.That(learn.Settings.VerbScenarios.Where(s => s.IsSelected).Select(s => s.Value), Is.EqualTo(new[]
        {
            ScenarioType.Card, ScenarioType.Present, ScenarioType.Imperfect, ScenarioType.ImperfectEndings
        }));
    }
}
