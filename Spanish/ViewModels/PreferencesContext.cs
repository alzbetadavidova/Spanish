using System;
using Spanish.Core;

namespace Spanish.ViewModels;

/// <summary>
/// The app preferences shared by the view models that change them. They all live in one file, so
/// each change has to start from what the others last chose; saving a record built from just one
/// of them would quietly reset the rest.
/// </summary>
public sealed class PreferencesContext(IFileStore<AppPreferences> store, AppPreferences preferences)
{
    public AppPreferences Current { get; private set; } = preferences;

    /// <summary>
    /// Applies <paramref name="change"/> and saves the result. Fire-and-forget on purpose: a failed
    /// write costs the preference next launch, which is not worth blocking the UI thread over.
    /// </summary>
    public void Update(Func<AppPreferences, AppPreferences> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        Current = change(Current);
        _ = store.SaveAsync(Current);
    }
}
