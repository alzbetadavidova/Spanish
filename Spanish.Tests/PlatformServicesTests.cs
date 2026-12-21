using Spanish.ViewModels;

namespace Spanish.Tests;

public class PlatformServicesTests
{
    [Test]
    public void Defaults_SuitTheDesktop_WhichHasNoReminders()
    {
        Assert.Multiple(() =>
        {
            Assert.That(PlatformServices.Reminders, Is.TypeOf<NoReminderScheduler>());
            Assert.That(PlatformServices.SuggestionRequests, Is.Not.Null);
        });
    }

    [Test]
    public void AppPaths_KeepEveryFileInTheOneDataDirectory()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Path.GetFileName(AppPaths.DataDirectory), Is.EqualTo("Spanish"));
            Assert.That(AppPaths.Library, Is.EqualTo(Path.Combine(AppPaths.DataDirectory, "library.json")));
            Assert.That(AppPaths.Preferences, Is.EqualTo(Path.Combine(AppPaths.DataDirectory, "preferences.json")));
            Assert.That(AppPaths.Settings, Is.EqualTo(Path.Combine(AppPaths.DataDirectory, "settings.json")));
        });
    }
}
