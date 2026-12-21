namespace Spanish.Core;

/// <summary>
/// Narrows a session to one kind of work, as a suggested session does. A focused session works
/// through the exercises that qualified when it started, and each leaves once it is answered
/// right, so the session ends instead of circling the same words forever.
/// </summary>
public enum SessionFocus
{
    /// <summary>An ordinary session: everything the settings match, for as long as you like.</summary>
    None,

    /// <summary>Exercises whose review date has arrived.</summary>
    Due,

    /// <summary>Words that are answered right less than <see cref="SessionFocusRules.WeakBelow"/> of the time.</summary>
    Weak,

    /// <summary>Words never answered, as many as the day's new-word limit still allows.</summary>
    New
}

public static class SessionFocusRules
{
    /// <summary>The same line the Stats page draws in red, so "weak" means one thing across the app.</summary>
    public const double WeakBelow = 0.5;

    /// <summary>
    /// The exercises of <paramref name="exercises"/> that a session focused on <paramref name="focus"/>
    /// takes on at <paramref name="now"/>. <paramref name="newWordBudget"/> caps how many new words a
    /// <see cref="SessionFocus.New"/> session meets; the others ignore it. <paramref name="knownRules"/> are the
    /// verb rules the user knows (see <see cref="LearnSession.KnownRules"/>), whose verbs come due later; none when null.
    /// </summary>
    public static IReadOnlyList<Exercise> Select(
        IReadOnlyList<Exercise> exercises, SessionFocus focus, DateTime now, int newWordBudget,
        IReadOnlySet<string>? knownRules = null)
    {
        ArgumentNullException.ThrowIfNull(exercises);
        var rules = knownRules ?? new HashSet<string>();
        return focus switch
        {
            SessionFocus.Due => exercises.Where(e => LearnSession.IsDue(e, now, rules)).ToList(),
            SessionFocus.Weak => exercises.Where(e => e.Unit.OverallIndex < WeakBelow).ToList(),
            SessionFocus.New => SelectNew(exercises, newWordBudget),
            _ => exercises
        };
    }

    /// <summary>Every exercise of the first <paramref name="budget"/> new words, in library order.</summary>
    private static List<Exercise> SelectNew(IReadOnlyList<Exercise> exercises, int budget)
    {
        var words = exercises
            .Where(e => e.Unit.IsNew)
            .Select(e => e.WordKey)
            .Distinct()
            .Take(Math.Max(0, budget))
            .ToHashSet();
        return exercises.Where(e => e.Unit.IsNew && words.Contains(e.WordKey)).ToList();
    }
}
