using System.Text.Json;
using Spanish.Core;

namespace Spanish.Tests;

public class ReminderTests
{
    private static readonly DateTime Now = new(2026, 9, 21, 10, 0, 0);

    private static SessionSuggestion Suggestion(SuggestionKind kind, int words) =>
        new(kind, "title", "detail", words, new SessionSettings(), SessionFocus.Due);

    [Test]
    public void NextOccurrence_TimeStillToComeToday_IsToday()
    {
        Assert.That(ReminderSchedule.NextOccurrence(Now, new TimeOnly(19, 0)), Is.EqualTo(new DateTime(2026, 9, 21, 19, 0, 0)));
    }

    [Test]
    public void NextOccurrence_TimeAlreadyPassed_IsTomorrow()
    {
        Assert.That(ReminderSchedule.NextOccurrence(Now, new TimeOnly(7, 30)), Is.EqualTo(new DateTime(2026, 9, 22, 7, 30, 0)));
    }

    [Test]
    public void NextOccurrence_ExactlyNow_IsTomorrow_SoSettingItDoesNotFireAtOnce()
    {
        Assert.That(ReminderSchedule.NextOccurrence(Now, new TimeOnly(10, 0)), Is.EqualTo(new DateTime(2026, 9, 22, 10, 0, 0)));
    }

    [Test]
    public void Message_NullSuggestions_Throws()
    {
        Assert.That(() => ReminderMessage.Build(null!), Throws.ArgumentNullException);
    }

    [Test]
    public void Message_NothingDue_StillNudgesGently()
    {
        var text = ReminderMessage.Build([Suggestion(SuggestionKind.New, 10)]);

        Assert.That(text, Is.EqualTo(new ReminderText("Time for Spanish", "A few minutes of Spanish? Your suggestions are waiting.")));
    }

    [Test]
    public void Message_WordsDue_SaysHowMany()
    {
        var text = ReminderMessage.Build([Suggestion(SuggestionKind.Topic, 4), Suggestion(SuggestionKind.Due, 23)]);

        Assert.That(text.Body, Is.EqualTo("23 words are ready to review."));
    }

    [Test]
    public void Message_OneWordDue_UsesTheSingular()
    {
        Assert.That(ReminderMessage.Build([Suggestion(SuggestionKind.Due, 1)]).Body, Is.EqualTo("1 word is ready to review."));
    }

    [Test]
    public void Preferences_FromAFileWrittenBeforeReminders_HaveThemOffAtSevenInTheEvening()
    {
        var preferences = JsonSerializer.Deserialize<AppPreferences>("""{ "Theme": "Dark" }""", JsonFileStore<AppPreferences>.Options)!;

        Assert.Multiple(() =>
        {
            Assert.That(preferences.Theme, Is.EqualTo(ThemeChoice.Dark));
            Assert.That(preferences.RemindersEnabled, Is.False);
            Assert.That(preferences.ReminderTime, Is.EqualTo(new TimeOnly(19, 0)));
        });
    }

    [Test]
    public void Preferences_RoundTripTheReminder()
    {
        var saved = new AppPreferences { RemindersEnabled = true, ReminderTime = new TimeOnly(7, 45) };

        var json = JsonSerializer.Serialize(saved, JsonFileStore<AppPreferences>.Options);

        Assert.That(JsonSerializer.Deserialize<AppPreferences>(json, JsonFileStore<AppPreferences>.Options), Is.EqualTo(saved));
    }
}
