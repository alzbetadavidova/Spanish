namespace Spanish.Core;

public record Exercise(LearnUnit Unit, ScenarioType Type, ConjugationPart Part = ConjugationPart.All)
{
    public string Key => Part == ConjugationPart.All ? $"{WordKey}:{Type}" : $"{WordKey}:{Type}:{Part}";

    /// <summary>Identifies the word regardless of the scenario.</summary>
    public string WordKey => $"{Unit.Kind}:{Unit.BaseValue.ToLowerInvariant()}";
}

/// <summary>Picks exercises one by one according to <see cref="SessionSettings"/> and records the answers.</summary>
public class LearnSession
{
    public const int RecentCapacity = 5;
    public const int RecentWordCapacity = 3;

    /// <summary>How many wholly regular verbs must be solid in a rule before the rule counts as known.</summary>
    public const int KnownRuleVerbs = 3;

    /// <summary>How many right answers in a row make a verb solid in a rule.</summary>
    public const int KnownRuleStrength = 3;

    /// <summary>How many times longer a verb that follows a known rule is left alone.</summary>
    public const int KnownRuleStretch = 3;

    /// <summary>The scenarios that practice a tense, and so may follow a rule.</summary>
    private static readonly ScenarioType[] RuleTypes =
        Enum.GetValues<ScenarioType>().Where(t => VerbFamilies.TenseOf(t) is not null).ToArray();

    private readonly LearnLibrary _library;
    private readonly ScenarioFactory _factory;
    private readonly IRandomSource _random;
    private readonly IClock _clock;
    private readonly LearnCache _recent = new(RecentCapacity);
    private readonly LearnCache _recentWords = new(RecentWordCapacity);

    /// <summary>
    /// For a focused session, the exercises still to get right; null for an ordinary session.
    /// Fixed when the session starts, so a library change cannot widen a suggested session. An edit that splits a
    /// verb's tense into parts, or joins them, changes its exercises' keys, so that verb leaves the session.
    /// </summary>
    private readonly HashSet<string>? _remaining;

    /// <param name="focus">Narrows the session to the exercises that qualify for it now; see <see cref="SessionFocus"/>.</param>
    public LearnSession(LearnLibrary library, SessionSettings settings, ScenarioFactory factory, IRandomSource random, IClock clock,
        SessionFocus focus = SessionFocus.None)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(clock);
        _library = library;
        _settings = settings;
        _factory = factory;
        _random = random;
        _clock = clock;
        Focus = focus;
        if (focus != SessionFocus.None)
        {
            var now = clock.Now;
            var chosen = SessionFocusRules.Select(GetExercises(library, settings), focus, now, NewWordBudget(library, settings, now),
                KnownRules(library.Units));
            _remaining = chosen.Select(e => e.Key).ToHashSet();
        }
    }

    public SessionFocus Focus { get; }

    private SessionSettings _settings;

    /// <summary>Can be replaced mid-session (e.g. after a topic rename) without losing the counters.</summary>
    public SessionSettings Settings
    {
        get => _settings;
        set => _settings = value ?? throw new ArgumentNullException(nameof(value));
    }
    public int Answered { get; private set; }
    public int CorrectCount { get; private set; }

    public static IReadOnlyList<Exercise> GetExercises(LearnLibrary library, SessionSettings settings)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(settings);
        return library.Units
            .Where(settings.Includes)
            .SelectMany(u => settings.ScenarioTypesFor(u.Kind)
                .Where(t => library.CanPractice(u, t))
                .SelectMany(t => u.PartsOf(t).Select(p => new Exercise(u, t, p))))
            .ToList();
    }

    /// <summary>Returns the next scenario, or null when no exercise matches the settings.</summary>
    public Scenario? Next()
    {
        var exercises = GetExercises(_library, Settings);
        if (_remaining is not null)
        {
            exercises = exercises.Where(e => _remaining.Contains(e.Key)).ToList();
        }
        if (exercises.Count == 0)
        {
            return null;
        }

        // Candidates, from most to least preferred: neither a recent exercise nor a recent word, then not a
        // recent exercise, then anything. Never repeating an exercise straight away wins over word variety.
        // The depths always leave at least one exercise and one word to choose from.
        var depth = Math.Min(RecentCapacity, exercises.Count - 1);
        var fresh = exercises.Where(e => !_recent.Has(e.Key, depth)).ToList();
        if (fresh.Count == 0)
        {
            // Only possible when exercises share a key, e.g. duplicate words in a hand-edited file.
            fresh = exercises.ToList();
        }

        // Prefer another word too, so a word doesn't come back straight away in a different scenario.
        var wordCount = exercises.Select(e => e.WordKey).Distinct().Count();
        var wordDepth = Math.Min(RecentWordCapacity, wordCount - 1);
        var freshWords = fresh.Where(e => !_recentWords.Has(e.WordKey, wordDepth)).ToList();
        if (freshWords.Count > 0)
        {
            fresh = freshWords;
        }

        // One reading of the clock and one count of the day's new words for the whole decision, so
        // every candidate is judged against the same moment.
        var now = _clock.Now;
        var newBudget = NewWordBudget(_library, Settings, now);
        var knownRules = KnownRules(_library.Units);
        var keyed = fresh.Select(e => (Exercise: e, Key: SortKey(e, now, newBudget, knownRules))).ToList();
        var best = keyed.Min(k => k.Key);
        var candidates = keyed.Where(k => k.Key == best).Select(k => k.Exercise).ToList();
        var exercise = candidates[_random.Next(candidates.Count)];
        return _factory.Create(exercise.Unit, exercise.Type, Settings.Direction, exercise.Part);
    }

    public void Record(Scenario scenario, bool correct)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        scenario.Unit.RecordAnswer(scenario.Type, correct, _clock.Now, scenario.Part);
        var exercise = new Exercise(scenario.Unit, scenario.Type, scenario.Part);
        _recent.Add(exercise.Key);
        // A word picked again by the fallback moves to the front, so the history keeps distinct words.
        _recentWords.Touch(exercise.WordKey);
        Answered++;
        if (correct)
        {
            CorrectCount++;
            _remaining?.Remove(exercise.Key);
        }
    }

    /// <summary>
    /// Which group an exercise falls into, in the order they are drawn from. A word that is due
    /// beats one that is not: a word not yet due is one you are still expected to know, and asking
    /// it early buys nothing. A word never seen comes next, while the day has room for it, and a
    /// word that is not due yet comes last, since the only reason to ask it is that nothing else
    /// is waiting. A new word past the day's limit is kept for when there is truly nothing else,
    /// rather than dropped, so a session always has something to show.
    /// </summary>
    private enum Bucket
    {
        Due,
        New,
        NotDue,
        NewOverBudget
    }

    /// <summary>
    /// How many more words may be met for the first time today. Counted over the whole library
    /// rather than the words these settings match, because the limit is on the day's learning and
    /// not on one session's; switching topic should not buy another ten words.
    /// </summary>
    public static int NewWordBudget(LearnLibrary library, SessionSettings settings, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.NewWordsPerDay is not { } limit)
        {
            return int.MaxValue;
        }

        var metToday = library.Units.Count(u => u.FirstSeen?.Date == now.Date);
        return Math.Max(0, limit - metToday);
    }

    /// <summary>
    /// The conjugation rules the user knows, e.g. "Preterite:ar": enough wholly regular verbs are solid in them, and
    /// the last answer to none of the rule's exercises was wrong. Counted over the whole library, like the day's new
    /// words, because knowing a rule doesn't depend on the topic practiced. A slip puts the rule back on the usual
    /// schedule until that verb is answered right again.
    /// </summary>
    public static IReadOnlySet<string> KnownRules(IEnumerable<LearnUnit> units)
    {
        ArgumentNullException.ThrowIfNull(units);
        var solid = new Dictionary<string, HashSet<string>>();
        var slipped = new HashSet<string>();
        foreach (var verb in units.OfType<Verb>())
        {
            foreach (var type in RuleTypes)
            {
                foreach (var part in verb.PartsOf(type))
                {
                    if (VerbFamilies.RuleOf(verb, type, part) is not { } rule || verb.GetProgress(type, part) is not { } progress)
                    {
                        continue;
                    }
                    if (progress.Recent is [.., { Correct: false }])
                    {
                        slipped.Add(rule);
                    }
                    else if (part == ConjugationPart.All && progress.Strength >= KnownRuleStrength)
                    {
                        // A verb in the file twice counts once.
                        (solid.TryGetValue(rule, out var verbs) ? verbs : solid[rule] = new HashSet<string>(StringComparer.OrdinalIgnoreCase))
                            .Add(verb.BaseValue.Trim());
                    }
                }
            }
        }
        return solid.Where(r => r.Value.Count >= KnownRuleVerbs && !slipped.Contains(r.Key)).Select(r => r.Key).ToHashSet();
    }

    /// <summary>
    /// Whether <paramref name="exercise"/> is due for review at <paramref name="now"/>, as a session ranks it:
    /// its review date has come (later for a verb following one of <paramref name="knownRules"/>), or it is the
    /// irregular forms of a tense so far practiced only through its regular ones.
    /// </summary>
    public static bool IsDue(Exercise exercise, DateTime now, IReadOnlySet<string> knownRules)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(knownRules);
        var progress = exercise.Unit.GetProgress(exercise.Type, exercise.Part);
        return progress is null
            ? IsUnmetIrregularPart(exercise)
            : progress.IsDue(now, FollowsKnownRule(exercise, knownRules) ? KnownRuleStretch : 1);
    }

    private static bool FollowsKnownRule(Exercise exercise, IReadOnlySet<string> knownRules) =>
        VerbFamilies.RuleOf(exercise.Unit, exercise.Type, exercise.Part) is { } rule && knownRules.Contains(rule);

    /// <summary>
    /// The irregular forms of a tense that was practiced as a whole (before they were tracked apart, or through
    /// the other part) are not known yet, so they are due.
    /// </summary>
    private static bool IsUnmetIrregularPart(Exercise exercise) =>
        exercise.Part == ConjugationPart.Irregular
        && exercise.Unit.GetProgress(exercise.Type, exercise.Part) is null
        && exercise.Unit.GetProgress(exercise.Type, ConjugationPart.Regular) is { Attempts: > 0 };

    /// <summary>Lower is picked first; ties are broken at random.</summary>
    private (int Bucket, double Within) SortKey(Exercise exercise, DateTime now, int newBudget, IReadOnlySet<string> knownRules)
    {
        // Random means random: it is the escape hatch from all of this, so it ranks everything equal.
        if (Settings.Order == SessionOrder.Random)
        {
            return ((int)Bucket.Due, 0);
        }

        var followsKnownRule = FollowsKnownRule(exercise, knownRules);
        var stretch = followsKnownRule ? KnownRuleStretch : 1;
        var progress = exercise.Unit.GetProgress(exercise.Type, exercise.Part);
        if (progress is not null && progress.IsDue(now, stretch))
        {
            // Negated, so the one that has been waiting longest sorts first.
            return ((int)Bucket.Due, -progress.Overdue(now, stretch).TotalMinutes);
        }

        // Behind everything that has been waiting.
        if (progress is null && IsUnmetIrregularPart(exercise))
        {
            return ((int)Bucket.Due, 0);
        }

        // A known verb that follows a rule the user knows teaches nothing new, so it waits behind the words never met.
        // A word never met still goes by the day's ration of new words.
        if (followsKnownRule && !exercise.Unit.IsNew)
        {
            return ((int)Bucket.NotDue, WithinBucket(progress));
        }

        // New is a property of the word, not of this exercise: a word already known in another
        // scenario costs nothing new to meet, so it must not spend the day's budget.
        var bucket = exercise.Unit.IsNew
            ? newBudget > 0 ? Bucket.New : Bucket.NewOverBudget
            : Bucket.NotDue;
        return ((int)bucket, WithinBucket(progress));
    }

    /// <summary>The order the settings ask for, deciding between words in the same group.</summary>
    private double WithinBucket(LearnProgress? progress) => Settings.Order switch
    {
        SessionOrder.LeastLearned => progress?.Index ?? -1,
        SessionOrder.LeastRecentlyPracticed => progress?.LastPracticed?.Ticks ?? -1,
        _ => 0
    };
}
