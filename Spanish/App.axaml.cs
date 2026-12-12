using Avalonia.Styling;
using System;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Spanish.Core;
using Spanish.ViewModels;
using Spanish.Views;

namespace Spanish;

public partial class App : Application
{
    private static readonly Uri SeedLibraryUri = new("avares://Spanish/Assets/library.json");

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Built inside the cases, not before them: with no lifetime to host it there is nothing to
        // build it for, and the UI tests start this app headless precisely so that they get the
        // real styles and resources without the real library and settings files behind them.
        switch (ApplicationLifetime)
        {
            case IClassicDesktopStyleApplicationLifetime desktop:
                desktop.MainWindow = new MainWindow { DataContext = CreateMainViewModel() };
                break;
            // Android (and the browser) give the app a single view instead of a window.
            case ISingleViewApplicationLifetime singleView:
                singleView.MainView = new MainView { DataContext = CreateMainViewModel() };
                break;
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static MainWindowViewModel CreateMainViewModel()
    {
        // User data lives outside the build output so builds never overwrite it. On Android this is the
        // app's own private directory, which only an uninstall clears.
        var dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Spanish");
        var clock = new SystemClock();
        var libraryStore = new JsonFileStore<LearnLibrary>(
            Path.Combine(dataDirectory, "library.json"),
            OpenSeedLibrary,
            () => new LearnLibrary(),
            clock);
        var preferencesStore = new JsonFileStore<AppPreferences>(
            Path.Combine(dataDirectory, "preferences.json"),
            openSeed: null,
            () => new AppPreferences(),
            clock);
        var settingsStore = new JsonFileStore<SessionSettings>(
            Path.Combine(dataDirectory, "settings.json"),
            openSeed: null,
            () => new SessionSettings(),
            clock);

        return new MainWindowViewModel(libraryStore, settingsStore, preferencesStore, new ThemeHost(), new SystemRandomSource(), clock);
    }

    /// <summary>

    /// <summary>
    /// Puts the chosen theme on the running application. ThemeVariant.Default is what makes the
    /// app follow the operating system, so "System" is an absence of a choice rather than a third
    /// variant of its own.
    /// </summary>
    private sealed class ThemeHost : IThemeHost
    {
        public void Apply(ThemeChoice theme) =>
            Current!.RequestedThemeVariant = theme switch
            {
                ThemeChoice.Light => ThemeVariant.Light,
                ThemeChoice.Dark => ThemeVariant.Dark,
                _ => ThemeVariant.Default
            };
    }
    /// The starter library travels inside the assembly rather than as a file next to the executable,
    /// because an apk has no such file. Deliberately not guarded with <c>AssetLoader.Exists</c>: if the
    /// resource ever stops being packed, the user should see "Couldn't open your library" rather than a
    /// silently empty one.
    /// </summary>
    private static Stream? OpenSeedLibrary() => AssetLoader.Open(SeedLibraryUri);
}
