using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Spanish.Core;

namespace Spanish.ViewModels;

/// <summary>
/// The app preferences shared by the view models that change them. They all live in one file, so
/// each change has to start from what the others last chose; saving a record built from just one
/// of them would quietly reset the rest.
/// </summary>
public sealed class PreferencesContext(IFileStore<AppPreferences> store, AppPreferences preferences)
{
    private Task _saving = Task.CompletedTask;

    public AppPreferences Current { get; private set; } = preferences;

    /// <summary>The save in flight, or the last one; lets a caller wait for the file to catch up.</summary>
    public Task Saving => _saving;

    /// <summary>
    /// Applies <paramref name="change"/> and saves the result. The caller does not wait: a failed
    /// write costs the preference next launch, which is not worth blocking the UI thread over.
    /// Saves run one after another, since they all write through the same temporary file, and each
    /// writes whatever is current when its turn comes, so the last change always wins.
    /// </summary>
    public void Update(Func<AppPreferences, AppPreferences> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        Current = change(Current);
        _saving = SaveAfterAsync(_saving);
    }

    private async Task SaveAfterAsync(Task previous)
    {
        await previous;
        try
        {
            await store.SaveAsync(Current);
        }
        catch (Exception e)
        {
            // Nothing awaits this and nothing on screen could show it, and a fault left here would
            // break the chain so that no later change is ever saved. So every failure stops here;
            // the next change saves everything again anyway.
            Trace.TraceWarning($"Couldn't save preferences: {e.Message}");
        }
    }
}
