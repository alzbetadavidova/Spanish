using Spanish.Core;
using Spanish.ViewModels;

namespace Spanish.Tests.ViewModels;

public class ReminderViewModelTests
{
    private InMemoryStore<AppPreferences> _store = null!;
    private FakeReminderScheduler _scheduler = null!;

    [SetUp]
    public void Setup()
    {
        _store = new InMemoryStore<AppPreferences>(new AppPreferences());
        _scheduler = new FakeReminderScheduler();
    }

    private ReminderViewModel Create(AppPreferences? preferences = null, IReminderScheduler? scheduler = null) =>
        new(new PreferencesContext(_store, preferences ?? new AppPreferences()), scheduler ?? _scheduler);

    [Test]
    public void Constructor_ShowsTheStoredChoice()
    {
        var reminder = Create(new AppPreferences { RemindersEnabled = true, ReminderTime = new TimeOnly(8, 15) });

        Assert.Multiple(() =>
        {
            Assert.That(reminder.IsSupported, Is.True);
            Assert.That(reminder.IsEnabled, Is.True);
            Assert.That(reminder.Time, Is.EqualTo(new TimeSpan(8, 15, 0)));
            Assert.That(reminder.BlockedMessage, Is.Null);
        });
    }

    [Test]
    public void Constructor_RemindersOn_SetsTheAlarmAgainWithoutAskingOrSaving()
    {
        Create(new AppPreferences { RemindersEnabled = true, ReminderTime = new TimeOnly(8, 15) });

        Assert.Multiple(() =>
        {
            Assert.That(_scheduler.Scheduled, Is.EqualTo(new[] { new TimeOnly(8, 15) }));
            Assert.That(_scheduler.PermissionRequests, Is.Zero);
            Assert.That(_store.SaveCount, Is.Zero);
        });
    }

    [Test]
    public void Constructor_RemindersOff_SetsNothing()
    {
        Create();

        Assert.That(_scheduler.Scheduled, Is.Empty);
    }

    [Test]
    public void Constructor_OnAPlatformWithoutReminders_ShowsThemOffAndSetsNothing()
    {
        var scheduler = new FakeReminderScheduler(isSupported: false);

        var reminder = Create(new AppPreferences { RemindersEnabled = true }, scheduler);

        Assert.Multiple(() =>
        {
            Assert.That(reminder.IsSupported, Is.False);
            Assert.That(reminder.IsEnabled, Is.False);
            Assert.That(scheduler.Scheduled, Is.Empty);
        });
    }

    [Test]
    public void TurningOn_WithPermission_SetsTheAlarmAndRemembersIt()
    {
        var reminder = Create(new AppPreferences { ReminderTime = new TimeOnly(20, 0) });

        reminder.IsEnabled = true;

        Assert.Multiple(() =>
        {
            Assert.That(_scheduler.PermissionRequests, Is.EqualTo(1));
            Assert.That(_scheduler.Scheduled, Is.EqualTo(new[] { new TimeOnly(20, 0) }));
            Assert.That(_store.Value.RemindersEnabled, Is.True);
            Assert.That(reminder.BlockedMessage, Is.Null);
        });
    }

    [Test]
    public void TurningOn_PermissionRefused_PutsTheSwitchBackAndSaysWhy()
    {
        _scheduler.GrantsPermission = false;
        var reminder = Create();

        reminder.IsEnabled = true;

        Assert.Multiple(() =>
        {
            Assert.That(reminder.IsEnabled, Is.False);
            Assert.That(reminder.BlockedMessage, Is.EqualTo(ReminderViewModel.BlockedText));
            Assert.That(_scheduler.Scheduled, Is.Empty);
            Assert.That(_scheduler.CancelCount, Is.Zero, "putting the switch back is not the user turning reminders off");
            Assert.That(_store.SaveCount, Is.Zero);
        });
    }

    [Test]
    public void TurningOn_AfterARefusalIsLifted_ClearsTheMessage()
    {
        _scheduler.GrantsPermission = false;
        var reminder = Create();
        reminder.IsEnabled = true;

        _scheduler.GrantsPermission = true;
        reminder.IsEnabled = true;

        Assert.Multiple(() =>
        {
            Assert.That(reminder.IsEnabled, Is.True);
            Assert.That(reminder.BlockedMessage, Is.Null);
        });
    }

    [Test]
    public void TurningOff_CancelsTheAlarmAndRemembersIt()
    {
        var reminder = Create(new AppPreferences { RemindersEnabled = true });

        reminder.IsEnabled = false;

        Assert.Multiple(() =>
        {
            Assert.That(_scheduler.CancelCount, Is.EqualTo(1));
            Assert.That(_store.Value.RemindersEnabled, Is.False);
            Assert.That(_store.SaveCount, Is.EqualTo(1));
        });
    }

    [Test]
    public void ChangingTheTime_WhileOn_MovesTheAlarmAndRemembersIt()
    {
        var reminder = Create(new AppPreferences { RemindersEnabled = true });
        _scheduler.Scheduled.Clear();

        reminder.Time = new TimeSpan(6, 45, 0);

        Assert.Multiple(() =>
        {
            Assert.That(_scheduler.Scheduled, Is.EqualTo(new[] { new TimeOnly(6, 45) }));
            Assert.That(_store.Value.ReminderTime, Is.EqualTo(new TimeOnly(6, 45)));
            Assert.That(_store.Value.RemindersEnabled, Is.True);
        });
    }

    [Test]
    public void ChangingTheTime_WhileOff_OnlyRemembersIt()
    {
        var reminder = Create();

        reminder.Time = new TimeSpan(6, 45, 0);

        Assert.Multiple(() =>
        {
            Assert.That(_scheduler.Scheduled, Is.Empty);
            Assert.That(_store.Value.ReminderTime, Is.EqualTo(new TimeOnly(6, 45)));
        });
    }

    [Test]
    public void ClearingTheTime_ChangesNothing()
    {
        var reminder = Create(new AppPreferences { RemindersEnabled = true });
        _scheduler.Scheduled.Clear();

        reminder.Time = null;

        Assert.Multiple(() =>
        {
            Assert.That(_scheduler.Scheduled, Is.Empty);
            Assert.That(_store.SaveCount, Is.Zero);
        });
    }

    [Test]
    public void NoReminderScheduler_SupportsNothing_AndRefusesPermission()
    {
        var none = new NoReminderScheduler();
        none.Schedule(new TimeOnly(9, 0));
        none.Cancel();

        Assert.Multiple(async () =>
        {
            Assert.That(none.IsSupported, Is.False);
            Assert.That(await none.RequestPermissionAsync(), Is.False);
        });
    }
}

public class PreferencesContextTests
{
    [Test]
    public void Update_NullChange_Throws()
    {
        var context = new PreferencesContext(new InMemoryStore<AppPreferences>(new AppPreferences()), new AppPreferences());

        Assert.That(() => context.Update(null!), Throws.ArgumentNullException);
    }

    [Test]
    public void ThemeAndReminder_SaveThroughOneRecord_SoNeitherResetsTheOther()
    {
        var store = new InMemoryStore<AppPreferences>(new AppPreferences());
        var context = new PreferencesContext(store, new AppPreferences());
        var appearance = new AppearanceViewModel(context, new FakeThemeHost());
        var reminder = new ReminderViewModel(context, new FakeReminderScheduler());

        reminder.IsEnabled = true;
        appearance.Theme = ThemeChoice.Dark;

        Assert.Multiple(() =>
        {
            Assert.That(store.Value.Theme, Is.EqualTo(ThemeChoice.Dark));
            Assert.That(store.Value.RemindersEnabled, Is.True);
            Assert.That(context.Current, Is.SameAs(store.Value));
        });
    }
}

public class SuggestionRequestsTests
{
    [Test]
    public void Request_IsKeptUntilTaken_AndTakenOnce()
    {
        var requests = new SuggestionRequests();
        var raised = 0;
        requests.Requested += (_, _) => raised++;

        requests.Request();

        Assert.Multiple(() =>
        {
            Assert.That(raised, Is.EqualTo(1));
            Assert.That(requests.IsPending, Is.True);
            Assert.That(requests.Take(), Is.True);
            Assert.That(requests.Take(), Is.False);
            Assert.That(requests.IsPending, Is.False);
        });
    }

    [Test]
    public void Request_WithNobodyListening_StillWaits()
    {
        var requests = new SuggestionRequests();

        requests.Request();

        Assert.That(requests.IsPending, Is.True);
    }
}

public class PlatformServicesTests
{
    [Test]
    public void Defaults_SuitTheDesktop_WhichHasNoReminders()
    {
        Assert.Multiple(() =>
        {
            Assert.That(PlatformServices.Reminders, Is.TypeOf<NoReminderScheduler>());
            Assert.That(PlatformServices.SuggestionRequests, Is.SameAs(PlatformServices.SuggestionRequests));
        });
    }

    [Test]
    public void AppPaths_KeepEveryFileInTheOneDataDirectory()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Path.GetFileName(AppPaths.DataDirectory), Is.EqualTo("Spanish"));
            Assert.That(AppPaths.Library, Is.EqualTo(Path.Combine(AppPaths.DataDirectory, "library.json")));
            Assert.That(AppPaths.Preferences, Is.EqualTo(Path.Combine(AppPaths.DataDirectory, "preferences.json")));
            Assert.That(AppPaths.Settings, Is.EqualTo(Path.Combine(AppPaths.DataDirectory, "settings.json")));
        });
    }
}
