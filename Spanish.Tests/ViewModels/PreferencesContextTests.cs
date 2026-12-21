using Spanish.Core;
using Spanish.ViewModels;

namespace Spanish.Tests.ViewModels;

public class PreferencesContextTests
{
    [Test]
    public void Update_NullChange_Throws()
    {
        var context = new PreferencesContext(new InMemoryStore<AppPreferences>(new AppPreferences()), new AppPreferences());

        Assert.That(() => context.Update(null!), Throws.ArgumentNullException);
    }

    [Test]
    public void ThemeAndReminder_SaveThroughOneRecord_SoNeitherResetsTheOther()
    {
        var store = new InMemoryStore<AppPreferences>(new AppPreferences());
        var context = new PreferencesContext(store, new AppPreferences());
        var appearance = new AppearanceViewModel(context, new FakeThemeHost());
        var reminder = new ReminderViewModel(context, new FakeReminderScheduler());

        reminder.IsEnabled = true;
        appearance.Theme = ThemeChoice.Dark;

        Assert.Multiple(() =>
        {
            Assert.That(store.Value.Theme, Is.EqualTo(ThemeChoice.Dark));
            Assert.That(store.Value.RemindersEnabled, Is.True);
            Assert.That(context.Current, Is.SameAs(store.Value));
        });
    }

    [Test]
    public async Task Saves_RunOneAfterAnother_AndTheLastChangeWins()
    {
        var store = new GatedStore<AppPreferences>();
        var context = new PreferencesContext(store, new AppPreferences());

        context.Update(p => p with { Theme = ThemeChoice.Dark });
        context.Update(p => p with { RemindersEnabled = true });
        Assert.That(store.Saved, Is.Empty, "the second save waits for the first, which is held at the gate");

        store.Release();
        await context.Saving;

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Has.Count.EqualTo(2));
            Assert.That(store.Saved[^1], Is.EqualTo(new AppPreferences { Theme = ThemeChoice.Dark, RemindersEnabled = true }));
        });
    }

    [TestCase(typeof(IOException))]
    [TestCase(typeof(UnauthorizedAccessException))]
    [TestCase(typeof(InvalidOperationException))]
    public async Task AFailedSave_IsNotFatal_AndTheNextOneStillRuns(Type failure)
    {
        var store = new InMemoryStore<AppPreferences>(new AppPreferences())
        {
            SaveException = (Exception)Activator.CreateInstance(failure)!
        };
        var context = new PreferencesContext(store, new AppPreferences());

        context.Update(p => p with { Theme = ThemeChoice.Dark });
        await context.Saving;
        store.SaveException = null;
        context.Update(p => p with { Theme = ThemeChoice.Light });
        await context.Saving;

        Assert.That(store.Value.Theme, Is.EqualTo(ThemeChoice.Light));
    }
}
