namespace Spanish.Core;

/// <summary>When the daily reminder goes off.</summary>
public static class ReminderSchedule
{
    /// <summary>
    /// The first moment after <paramref name="now"/> the clock reads <paramref name="at"/>: later
    /// today if that time is still to come, otherwise tomorrow. Exactly now counts as passed, so a
    /// reminder set for this minute does not fire the moment it is set.
    /// </summary>
    public static DateTime NextOccurrence(DateTime now, TimeOnly at)
    {
        var today = now.Date + at.ToTimeSpan();
        return today > now ? today : today.AddDays(1);
    }
}

public record ReminderText(string Title, string Body);

/// <summary>What the daily reminder says.</summary>
public static class ReminderMessage
{
    public const string Title = "Time for Spanish";
    public const string NothingDueBody = "A few minutes of Spanish? Your suggestions are waiting.";

    /// <summary>
    /// Names the due words when there are any, since that is the reason to practise today rather
    /// than tomorrow. With none due the reminder still goes off, as asked, but says so gently.
    /// </summary>
    public static ReminderText Build(IReadOnlyList<SessionSuggestion> suggestions)
    {
        ArgumentNullException.ThrowIfNull(suggestions);
        var due = suggestions.FirstOrDefault(s => s.Kind == SuggestionKind.Due);
        return due is null
            ? new ReminderText(Title, NothingDueBody)
            : new ReminderText(Title, due.WordCount == 1
                ? "1 word is ready to review."
                : $"{due.WordCount} words are ready to review.");
    }
}
