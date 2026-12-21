using System;

namespace Spanish;

/// <summary>
/// Carries "open the suggestions" from outside the app - a tapped reminder - to the view models.
/// The tap can arrive before the library has loaded, so a request is kept until someone takes it.
/// </summary>
public sealed class SuggestionRequests
{
    public event EventHandler? Requested;

    public bool IsPending { get; private set; }

    public void Request()
    {
        IsPending = true;
        Requested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Returns whether a request was waiting, and clears it.</summary>
    public bool Take()
    {
        var pending = IsPending;
        IsPending = false;
        return pending;
    }
}

/// <summary>
/// What a platform head plugs into the shared app before it starts. The defaults suit the desktop,
/// which has no reminders.
/// </summary>
public static class PlatformServices
{
    public static ViewModels.IReminderScheduler Reminders { get; set; } = new ViewModels.NoReminderScheduler();

    public static SuggestionRequests SuggestionRequests { get; } = new();
}
