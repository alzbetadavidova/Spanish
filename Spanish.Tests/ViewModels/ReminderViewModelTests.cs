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
    public async Task NoReminderScheduler_SupportsNothing_AndRefusesPermission()
    {
        var none = new NoReminderScheduler();
        none.Schedule(new TimeOnly(9, 0));
        none.Cancel();

        var granted = await none.RequestPermissionAsync();

        Assert.Multiple(() =>
        {
            Assert.That(none.IsSupported, Is.False);
            Assert.That(none.CanNotify, Is.False);
            Assert.That(granted, Is.False);
        });
    }

    [Test]
    public void Constructor_RemindersOnButBlockedInSystemSettings_SaysWhyNothingArrives()
    {
        _scheduler.CanNotify = false;

        var reminder = Create(new AppPreferences { RemindersEnabled = true });

        Assert.Multiple(() =>
        {
            Assert.That(reminder.IsEnabled, Is.True, "the user's choice stands; only the system is in the way");
            Assert.That(reminder.BlockedMessage, Is.EqualTo(ReminderViewModel.BlockedText));
            Assert.That(_scheduler.Scheduled, Has.Count.EqualTo(1), "so reminders resume once allowed again");
        });
    }

    [Test]
    public void Constructor_RemindersOffAndBlocked_SaysNothing()
    {
        _scheduler.CanNotify = false;

        Assert.That(Create().BlockedMessage, Is.Null);
    }

    [Test]
    public void TurningOff_ClearsAWarningThatNoLongerApplies()
    {
        _scheduler.CanNotify = false;
        var reminder = Create(new AppPreferences { RemindersEnabled = true });

        reminder.IsEnabled = false;

        Assert.That(reminder.BlockedMessage, Is.Null);
    }

    [Test]
    public void TurningOffWhileThePromptIsUp_IsNotUndoneByALateYes()
    {
        _scheduler.PendingPermission = new TaskCompletionSource<bool>();
        var reminder = Create();
        reminder.IsEnabled = true;

        reminder.IsEnabled = false;
        _scheduler.PendingPermission.SetResult(true);

        Assert.Multiple(() =>
        {
            Assert.That(reminder.IsEnabled, Is.False);
            Assert.That(_scheduler.Scheduled, Is.Empty);
            Assert.That(_store.Value.RemindersEnabled, Is.False);
            Assert.That(reminder.BlockedMessage, Is.Null);
        });
    }

    [Test]
    public void TurningOffWhileThePromptIsUp_IsNotUndoneByALateNo()
    {
        _scheduler.PendingPermission = new TaskCompletionSource<bool>();
        var reminder = Create();
        reminder.IsEnabled = true;

        reminder.IsEnabled = false;
        _scheduler.PendingPermission.SetResult(false);

        Assert.That(reminder.BlockedMessage, Is.Null, "nothing was refused that the user still wants");
    }

    [Test]
    public void TurningOn_ThePromptFails_PutsTheSwitchBackLikeARefusal()
    {
        _scheduler.PermissionFailure = new InvalidOperationException("no activity");
        var reminder = Create();

        reminder.IsEnabled = true;

        Assert.Multiple(() =>
        {
            Assert.That(reminder.IsEnabled, Is.False);
            Assert.That(reminder.BlockedMessage, Is.EqualTo(ReminderViewModel.BlockedText));
            Assert.That(_scheduler.Scheduled, Is.Empty);
            Assert.That(_store.SaveCount, Is.Zero);
        });
    }

    [TestCase(true, false, true)]
    [TestCase(true, true, false)]
    [TestCase(false, false, false)]
    public void RefreshBlocked_WarnsOnlyWhileOnAndBlocked(bool enabled, bool canNotify, bool warns)
    {
        var reminder = Create(new AppPreferences { RemindersEnabled = enabled });

        _scheduler.CanNotify = canNotify;
        reminder.RefreshBlocked();

        Assert.That(reminder.BlockedMessage, warns ? Is.EqualTo(ReminderViewModel.BlockedText) : Is.Null);
    }
}
