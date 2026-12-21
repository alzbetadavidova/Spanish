namespace Spanish.Core;

public enum SuggestionKind
{
    Due,
    Topic,
    Weak,
    New
}

/// <summary>A session the app offers to start, with the settings and focus that make it up.</summary>
public record SessionSuggestion(
    SuggestionKind Kind,
    string Title,
    string Detail,
    int WordCount,
    SessionSettings Settings,
    SessionFocus Focus);

/// <summary>Works out which suggested sessions have anything in them right now.</summary>
public static class SessionSuggester
{
    /// <summary>
    /// The suggestions worth showing, in the order they are shown: due words first, since they are
    /// the ones about to be forgotten, then the topic most behind, then weak words, then new ones.
    /// A suggestion with no words in it is left out.
    /// </summary>
    /// <param name="settings">
    /// The user's own settings. Suggestions keep their scenarios, order, direction and new-word
    /// limit, but reach across every word type and topic.
    /// </param>
    public static IReadOnlyList<SessionSuggestion> Suggest(LearnLibrary library, SessionSettings settings, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(settings);

        var everything = settings with
        {
            IncludeNouns = true,
            IncludeVerbs = true,
            IncludeAdjectives = true,
            IncludePrepositions = true,
            IncludeNumerals = true,
            Topics = []
        };
        var exercises = LearnSession.GetExercises(library, everything);
        var budget = LearnSession.NewWordBudget(library, everything, now);
        var knownRules = LearnSession.KnownRules(library.Units);

        List<SessionSuggestion> suggestions = [];
        var due = WordCount(SessionFocusRules.Select(exercises, SessionFocus.Due, now, budget, knownRules));
        if (due > 0)
        {
            suggestions.Add(new SessionSuggestion(SuggestionKind.Due, "Due for review",
                $"{Words(due)} ready to review", due, everything, SessionFocus.Due));
        }

        if (MostBehindTopic(library, everything, now, knownRules) is { } topic)
        {
            suggestions.Add(topic);
        }

        var weak = WordCount(SessionFocusRules.Select(exercises, SessionFocus.Weak, now, budget, knownRules));
        if (weak > 0)
        {
            suggestions.Add(new SessionSuggestion(SuggestionKind.Weak, "Weak words",
                $"{Words(weak)} you often miss", weak, everything, SessionFocus.Weak));
        }

        var fresh = WordCount(SessionFocusRules.Select(exercises, SessionFocus.New, now, budget, knownRules));
        if (fresh > 0)
        {
            suggestions.Add(new SessionSuggestion(SuggestionKind.New, "New words",
                $"Meet {Words(fresh, "new word")}", fresh, everything, SessionFocus.New));
        }

        return suggestions;
    }

    /// <summary>"1 word", "23 words".</summary>
    public static string Words(int count, string noun = "word") => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    /// <summary>
    /// The topic with the most due words, or null when no topic has any. Ties go to the topic left
    /// alone longest, since that is the one most likely to be slipping. Numerals are left out: they
    /// have no topics, and the topic filter would let all of them in.
    /// </summary>
    private static SessionSuggestion? MostBehindTopic(LearnLibrary library, SessionSettings everything, DateTime now,
        IReadOnlySet<string> knownRules)
    {
        var best = library.Topics
            .Select(topic =>
            {
                var settings = everything with { IncludeNumerals = false, Topics = [topic] };
                var exercises = LearnSession.GetExercises(library, settings);
                var due = WordCount(SessionFocusRules.Select(exercises, SessionFocus.Due, now, 0, knownRules));
                var last = exercises.Select(e => e.Unit.GetProgress(e.Type, e.Part)?.LastPracticed).Max() ?? DateTime.MinValue;
                return (Topic: topic, Settings: settings, Due: due, Last: last);
            })
            .Where(t => t.Due > 0)
            .OrderByDescending(t => t.Due)
            .ThenBy(t => t.Last)
            .FirstOrDefault();

        return best.Topic is null
            ? null
            : new SessionSuggestion(SuggestionKind.Topic, best.Topic,
                $"{Words(best.Due)} due in this topic", best.Due, best.Settings, SessionFocus.Due);
    }

    private static int WordCount(IReadOnlyList<Exercise> exercises) => exercises.Select(e => e.WordKey).Distinct().Count();
}
