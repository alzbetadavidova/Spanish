using System;
using System.IO;

namespace Spanish;

/// <summary>
/// Where the user's files live. Shared because the Android reminder reads them while the app
/// itself is not running, and has to look in the same place the app writes to.
/// </summary>
public static class AppPaths
{
    /// <summary>
    /// Outside the build output so builds never overwrite it. On Android this is the app's own
    /// private directory, which only an uninstall clears.
    /// </summary>
    public static string DataDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Spanish");

    public static string Library => Path.Combine(DataDirectory, "library.json");
    public static string Preferences => Path.Combine(DataDirectory, "preferences.json");
    public static string Settings => Path.Combine(DataDirectory, "settings.json");
}
