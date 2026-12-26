using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Spanish.Core;

namespace Spanish.ViewModels;

public record NavItem(string Label, string Icon, IPage Page);

public partial class MainWindowViewModel(
    IFileStore<LearnLibrary> libraryStore,
    IFileStore<SessionSettings> settingsStore,
    IFileStore<AppPreferences> preferencesStore,
    IThemeHost themeHost,
    IReminderScheduler reminders,
    SuggestionRequests suggestionRequests,
    IRandomSource random,
    IClock clock) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoading))]
    private IReadOnlyList<NavItem> _navItems = [];

    [ObservableProperty]
    private NavItem? _selectedNav;

    [ObservableProperty]
    private IPage? _currentPage;

    [ObservableProperty]
    private LibraryContext? _context;

    [ObservableProperty]
    private string? _notice;

    [ObservableProperty]
    private string? _loadError;

    public bool IsLoading => NavItems.Count == 0 && LoadError is null;

    private bool _initialized;

    /// <summary>
    /// Loads the data and builds the pages, once. Failures are shown through <see cref="LoadError"/>.
    /// The view calls this whenever it attaches, which on Android can happen more than once per run,
    /// so a second call must not reload the library and throw away the session in progress.
    /// </summary>
    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }
        _initialized = true;

        try
        {
            await LoadAsync();
        }
        catch (Exception e)
        {
            // Top-level boundary: this runs from the view attaching, where an exception would
            // end the app while it still shows "Loading". Show the reason instead.
            LoadError = $"Couldn't open your library: {e.Message}";
            OnPropertyChanged(nameof(IsLoading));
        }
    }

    private async Task LoadAsync()
    {
        var library = await libraryStore.LoadAsync();
        var settings = await settingsStore.LoadAsync();
        // A damaged preferences file just falls back to following the system; it is not worth a
        // notice of its own next to a damaged library or settings file.
        var preferences = await preferencesStore.LoadAsync();
        var preferencesContext = new PreferencesContext(preferencesStore, preferences.Value);
        var appearance = new AppearanceViewModel(preferencesContext, themeHost);
        var reminder = new ReminderViewModel(preferencesContext, reminders);

        if (library.CorruptFileBackupPath is not null)
        {
            Notice = $"Your library file was damaged, so it was moved to {library.CorruptFileBackupPath} and the starter library was loaded.";
        }
        else if (settings.CorruptFileBackupPath is not null)
        {
            Notice = "Your session settings were damaged and have been reset.";
        }

        Context = new LibraryContext(library.Value, libraryStore);
        // Upgraded on every load rather than saved straight away: it changes nothing once the user saves their choice.
        var learn = new LearnViewModel(Context, settingsStore, settings.Value.Upgraded(), random, clock, appearance, reminder);
        NavItems =
        [
            new("Learn", "M12 3L1 9l11 6 9-4.9V17h2V9L12 3z", learn),
            new("Library", "M4 6H2v14c0 1.1.9 2 2 2h14v-2H4V6zm16-4H8c-1.1 0-2 .9-2 2v12c0 1.1.9 2 2 2h12c1.1 0 2-.9 2-2V4c0-1.1-.9-2-2-2z", new LibraryViewModel(Context)),
            new("Stats", "M5 9.2h3V19H5zM10.6 5h2.8v14h-2.8zm5.6 8H19v6h-2.8z", new StatsViewModel(Context, clock))
        ];
        SelectedNav = NavItems[0];

        // A tapped reminder may have arrived while the library was loading; it waited for this.
        suggestionRequests.Requested += (_, _) => ShowSuggestions(learn);
        ShowSuggestions(learn);
    }

    /// <summary>Takes a waiting request to see the suggestions, if there is one, and shows them on Learn.</summary>
    private void ShowSuggestions(LearnViewModel learn)
    {
        if (!suggestionRequests.Take())
        {
            return;
        }
        SelectedNav = NavItems[0];
        learn.OpenSuggestions();
    }

    partial void OnSelectedNavChanged(NavItem? value)
    {
        if (value is null)
        {
            return;
        }
        CurrentPage?.OnDeactivated();
        value.Page.OnActivated();
        CurrentPage = value.Page;
    }

    [RelayCommand]
    private void DismissNotice() => Notice = null;
}
