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
        }
    }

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
            _scheduler.Cancel();
            _preferences.Update(p => p with { RemindersEnabled = false });
            return;
        }

        if (!await _scheduler.RequestPermissionAsync())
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
