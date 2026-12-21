using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Spanish.Core;

namespace Spanish.ViewModels;

/// <summary>
/// Sets the daily reminder on the device. Only Android has one; elsewhere <see cref="IsSupported"/>
/// is false and the settings row is hidden.
/// </summary>
public interface IReminderScheduler
{
    bool IsSupported { get; }

    /// <summary>Whether a notification posted now would be shown, rather than dropped by a system setting.</summary>
    bool CanNotify { get; }

    /// <summary>Asks for permission to show notifications, where the platform wants one. Returns whether it was given.</summary>
    Task<bool> RequestPermissionAsync();

    /// <summary>Sets the reminder to go off every day at <paramref name="at"/>, replacing any earlier one.</summary>
    void Schedule(TimeOnly at);

    void Cancel();
}

/// <summary>For platforms with no way to remind anyone while the app is closed.</summary>
public sealed class NoReminderScheduler : IReminderScheduler
{
    public bool IsSupported => false;
    public bool CanNotify => false;
    public Task<bool> RequestPermissionAsync() => Task.FromResult(false);
    public void Schedule(TimeOnly at) { }
    public void Cancel() { }
}

/// <summary>
/// The daily reminder switch and time. Like the theme it applies the moment it changes rather
/// than waiting for Start session.
/// </summary>
public partial class ReminderViewModel : ObservableObject
{
    public const string BlockedText =
        "Notifications are turned off for Spanish. Allow them in your phone's settings to get reminders.";

    private readonly PreferencesContext _preferences;
    private readonly IReminderScheduler _scheduler;

    // Set while the switch is put back after a refusal, so that undoing it is not taken as the user
    // turning reminders off.
    private bool _reverting;

    public ReminderViewModel(PreferencesContext preferences, IReminderScheduler scheduler)
    {
        _preferences = preferences;
        _scheduler = scheduler;
        _isEnabled = scheduler.IsSupported && preferences.Current.RemindersEnabled;
        _time = preferences.Current.ReminderTime.ToTimeSpan();
        // Setting it again is harmless - it replaces the earlier one - and covers whatever cleared
        // it since, such as the app being updated or force-stopped.
        if (_isEnabled)
        {
            scheduler.Schedule(preferences.Current.ReminderTime);
            // Turned off in system settings since: the switch still says on, so say why nothing arrives.
            // The alarm stays set, so reminders come back as soon as they are allowed again.
            _blockedMessage = BlockedWarning();
        }
    }

    /// <summary>
    /// Looks again at whether the system lets reminders through. Called when the settings pane
    /// opens, since the user may have gone to system settings and changed it while the app was open.
    /// </summary>
    public void RefreshBlocked() => BlockedMessage = BlockedWarning();

    private string? BlockedWarning() => IsEnabled && !_scheduler.CanNotify ? BlockedText : null;

    public bool IsSupported => _scheduler.IsSupported;

    [ObservableProperty]
    private bool _isEnabled;

    /// <summary>A TimeSpan because that is what TimePicker binds to; null only while the picker is cleared.</summary>
    [ObservableProperty]
    private TimeSpan? _time;

    [ObservableProperty]
    private string? _blockedMessage;

    partial void OnIsEnabledChanged(bool value)
    {
        if (!_reverting)
        {
            _ = ApplyEnabledAsync(value);
        }
    }

    partial void OnTimeChanged(TimeSpan? value)
    {
        if (value is not { } time)
        {
            return;
        }
        var at = TimeOnly.FromTimeSpan(time);
        _preferences.Update(p => p with { ReminderTime = at });
        if (IsEnabled)
        {
            _scheduler.Schedule(at);
        }
    }

    private async Task ApplyEnabledAsync(bool enabled)
    {
        if (!enabled)
        {
            // Off is off: a warning that reminders are blocked no longer applies.
            BlockedMessage = null;
            _scheduler.Cancel();
            _preferences.Update(p => p with { RemindersEnabled = false });
            return;
        }

        bool granted;
        try
        {
            granted = await _scheduler.RequestPermissionAsync();
        }
        catch (Exception e)
        {
            // Nothing awaits this - it runs from a property setter - so anything left to escape
            // would vanish and leave the switch on with no reminder set. The platform's own
            // exception types are not ours to list, hence the catch-all at this boundary.
            System.Diagnostics.Trace.TraceWarning($"Couldn't ask for notification permission: {e.Message}");
            granted = false;
        }

        // Switched off again while Android's prompt was up: the later answer must not turn it back on.
        if (!IsEnabled)
        {
            return;
        }

        if (!granted)
        {
            BlockedMessage = BlockedText;
            _reverting = true;
            IsEnabled = false;
            _reverting = false;
            return;
        }

        BlockedMessage = null;
        _scheduler.Schedule(_preferences.Current.ReminderTime);
        _preferences.Update(p => p with { RemindersEnabled = true });
    }
}
