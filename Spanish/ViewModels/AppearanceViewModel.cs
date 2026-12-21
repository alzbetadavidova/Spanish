using CommunityToolkit.Mvvm.ComponentModel;
using Spanish.Core;

namespace Spanish.ViewModels;

/// <summary>
/// Applies the chosen theme to the running app. Kept behind an interface so the view model can be
/// tested without an Application instance, which only exists once Avalonia has started.
/// </summary>
public interface IThemeHost
{
    void Apply(ThemeChoice theme);
}

/// <summary>
/// The theme picker. Unlike the session settings it sits beside, this applies the moment it
/// changes rather than waiting for a Start session, so there is no staging and no Apply button:
/// the user sees the result while the pane is still open, which is the only way to judge a theme.
/// Saving is fire-and-forget on purpose - a failed write costs the preference next launch, which
/// is not worth blocking the UI thread or showing an error over.
/// </summary>
public partial class AppearanceViewModel : ObservableObject
{
    private readonly PreferencesContext _preferences;
    private readonly IThemeHost _host;

    public AppearanceViewModel(PreferencesContext preferences, IThemeHost host)
    {
        _preferences = preferences;
        _host = host;
        _theme = preferences.Current.Theme;
        // The stored choice has to reach the app at startup too, not only when the user changes it.
        host.Apply(_theme);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSystem), nameof(IsLight), nameof(IsDark))]
    private ThemeChoice _theme;

    /// <summary>
    /// The three choices as bindable flags. RadioButton binds IsChecked both ways, and setting one
    /// to false while another is being set to true would otherwise fight the group, so only a true
    /// is acted on; the group itself guarantees exactly one is.
    /// </summary>
    public bool IsSystem
    {
        get => Theme == ThemeChoice.System;
        set { if (value) { Theme = ThemeChoice.System; } }
    }

    public bool IsLight
    {
        get => Theme == ThemeChoice.Light;
        set { if (value) { Theme = ThemeChoice.Light; } }
    }

    public bool IsDark
    {
        get => Theme == ThemeChoice.Dark;
        set { if (value) { Theme = ThemeChoice.Dark; } }
    }

    partial void OnThemeChanged(ThemeChoice value)
    {
        _host.Apply(value);
        // Through the shared context, so the reminder settings in the same file are kept.
        _preferences.Update(p => p with { Theme = value });
    }
}
