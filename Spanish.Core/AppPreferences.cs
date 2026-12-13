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
    public ThemeChoice Theme { get; init; } = ThemeChoice.System;
}
