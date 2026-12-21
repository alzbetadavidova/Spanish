namespace Spanish.Core;

/// <summary>Which look the user picked, independent of any learning session.</summary>
public enum ThemeChoice
{
    /// <summary>Follow whatever the operating system is set to.</summary>
    System,
    Light,
    Dark
}

/// <summary>
/// Settings about the app itself rather than about a session. Kept in its own file and its own
/// record because session settings are staged and applied together when a session starts, whereas
/// these take effect the moment they change and outlive any session.
/// </summary>
public record AppPreferences
{
    /// <summary>Early evening: after work, before the day is over and the words are forgotten.</summary>
    public static readonly TimeOnly DefaultReminderTime = new(19, 0);

    public ThemeChoice Theme { get; init; } = ThemeChoice.System;

    /// <summary>Off until asked for: a notification nobody turned on is the quickest way to get one blocked.</summary>
    public bool RemindersEnabled { get; init; }

    public TimeOnly ReminderTime { get; init; } = DefaultReminderTime;
}
