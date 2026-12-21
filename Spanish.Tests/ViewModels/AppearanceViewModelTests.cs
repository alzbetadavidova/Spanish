using Spanish.Core;
using Spanish.ViewModels;

namespace Spanish.Tests.ViewModels;

public class AppearanceViewModelTests
{
    private InMemoryStore<AppPreferences> _store = null!;
    private FakeThemeHost _host = null!;

    [SetUp]
    public void Setup()
    {
        _store = new InMemoryStore<AppPreferences>(new AppPreferences());
        _host = new FakeThemeHost();
    }

    private AppearanceViewModel Create(ThemeChoice theme = ThemeChoice.System) =>
        new(new PreferencesContext(_store, new AppPreferences { Theme = theme }), _host);

    [Test]
    public void Constructor_AppliesTheStoredChoice_SoAStartedAppLooksRightWithoutATouch()
    {
        Create(ThemeChoice.Dark);

        Assert.That(_host.Last, Is.EqualTo(ThemeChoice.Dark));
    }

    [Test]
    public void Constructor_DoesNotSave_BecauseNothingWasChosenYet()
    {
        Create(ThemeChoice.Dark);

        Assert.That(_store.SaveCount, Is.Zero);
    }

    [Test]
    public void ChoosingATheme_AppliesItAndRemembersIt()
    {
        var appearance = Create();

        appearance.Theme = ThemeChoice.Light;

        Assert.Multiple(() =>
        {
            Assert.That(_host.Last, Is.EqualTo(ThemeChoice.Light));
            Assert.That(_store.Value.Theme, Is.EqualTo(ThemeChoice.Light));
        });
    }

    [Test]
    public void System_IsTheDefault_SoANewInstallFollowsTheComputer()
    {
        var appearance = Create();

        Assert.Multiple(() =>
        {
            Assert.That(appearance.Theme, Is.EqualTo(ThemeChoice.System));
            Assert.That(appearance.IsSystem, Is.True);
            Assert.That(appearance.IsLight, Is.False);
            Assert.That(appearance.IsDark, Is.False);
        });
    }

    [Test]
    public void TickingAChoice_SelectsIt()
    {
        var appearance = Create();

        appearance.IsDark = true;

        Assert.Multiple(() =>
        {
            Assert.That(appearance.Theme, Is.EqualTo(ThemeChoice.Dark));
            Assert.That(appearance.IsDark, Is.True);
            Assert.That(appearance.IsSystem, Is.False);
        });
    }

    [Test]
    public void UntickingAChoice_ChangesNothing_SoTheGroupDecidesRatherThanTheOrderOfEvents()
    {
        // A radio group clears the old choice and sets the new one. Acting on the clear would
        // mean the result depended on which of the two notifications arrived last.
        var appearance = Create(ThemeChoice.Dark);

        appearance.IsDark = false;

        Assert.That(appearance.Theme, Is.EqualTo(ThemeChoice.Dark));
    }

    [Test]
    public void ChoosingAThemeTwice_OnlyActsOnce()
    {
        var appearance = Create(ThemeChoice.Light);
        _host.Applied.Clear();

        appearance.Theme = ThemeChoice.Light;

        Assert.Multiple(() =>
        {
            Assert.That(_host.Applied, Is.Empty, "setting the same value raises no change");
            Assert.That(_store.SaveCount, Is.Zero);
        });
    }

    [Test]
    public void TheFlags_ReportTheChoiceTheyStandFor()
    {
        var appearance = Create();

        appearance.Theme = ThemeChoice.Light;

        Assert.Multiple(() =>
        {
            Assert.That(appearance.IsLight, Is.True);
            Assert.That(appearance.IsDark, Is.False);
            Assert.That(appearance.IsSystem, Is.False);
        });
    }
}
