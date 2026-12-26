using System.Text.Json.Serialization;

namespace Spanish.Core;

public record SessionSettings : IJsonOnDeserialized
{
    public const int DefaultNewWordsPerDay = 10;

    public static readonly IReadOnlyList<ScenarioType> DefaultNounScenarioTypes =
        [ScenarioType.Card, ScenarioType.Fill, ScenarioType.Gender];

    public static readonly IReadOnlyList<ScenarioType> DefaultVerbScenarioTypes =
    [
        ScenarioType.Card, ScenarioType.Fill, ScenarioType.Present, ScenarioType.Preterite,
        ScenarioType.PresentEndings, ScenarioType.PreteriteEndings, ScenarioType.Imperfect, ScenarioType.ImperfectEndings
    ];

    /// <summary>
    /// Raise it, and add the step to <see cref="Upgraded"/>, when a new scenario should reach the settings people
    /// already saved. Settings files keep the chosen scenarios as a list, so a new default would otherwise never
    /// reach them.
    /// </summary>
    public const int CurrentScenariosVersion = 1;

    /// <summary>
    /// The verb scenarios added in version 1, each with the scenarios that already practice the same skill: the
    /// imperfect joins whoever types single forms, its endings whoever fills in endings.
    /// </summary>
    private static readonly (ScenarioType Added, ScenarioType[] Alike)[] AddedInVersion1 =
    [
        (ScenarioType.Imperfect, [ScenarioType.Present, ScenarioType.Preterite]),
        (ScenarioType.ImperfectEndings, [ScenarioType.PresentEndings, ScenarioType.PreteriteEndings])
    ];

    public static readonly IReadOnlyList<ScenarioType> DefaultAdjectiveScenarioTypes =
        [ScenarioType.Card, ScenarioType.Fill, ScenarioType.PairWithNoun];

    public static readonly IReadOnlyList<ScenarioType> DefaultPrepositionScenarioTypes =
        [ScenarioType.Card, ScenarioType.Fill, ScenarioType.PairWithNoun];

    public static readonly IReadOnlyList<ScenarioType> DefaultNumeralScenarioTypes = Numeral.ScenarioTypes;

    // Setters replace null (possible in hand-edited JSON) with an empty list.
    private readonly IReadOnlyList<ScenarioType> _nounScenarioTypes = DefaultNounScenarioTypes;
    // Not readonly: OnDeserialized upgrades these two.
    private IReadOnlyList<ScenarioType> _verbScenarioTypes = DefaultVerbScenarioTypes;
    private int _scenariosVersion;
    private readonly IReadOnlyList<ScenarioType> _adjectiveScenarioTypes = DefaultAdjectiveScenarioTypes;
    private readonly IReadOnlyList<ScenarioType> _prepositionScenarioTypes = DefaultPrepositionScenarioTypes;
    private readonly IReadOnlyList<ScenarioType> _numeralScenarioTypes = DefaultNumeralScenarioTypes;
    private readonly IReadOnlyList<string> _topics = [];
    // The setter floors a hand-edited negative at zero, which reads the same: no new words.
    private readonly int? _newWordsPerDay = DefaultNewWordsPerDay;

    public bool IncludeNouns { get; init; } = true;
    public bool IncludeVerbs { get; init; } = true;
    public bool IncludeAdjectives { get; init; } = true;
    public bool IncludePrepositions { get; init; } = true;
    public bool IncludeNumerals { get; init; } = true;

    public IReadOnlyList<ScenarioType> NounScenarioTypes
    {
        get => _nounScenarioTypes;
        init => _nounScenarioTypes = value ?? [];
    }

    public IReadOnlyList<ScenarioType> VerbScenarioTypes
    {
        get => _verbScenarioTypes;
        init => _verbScenarioTypes = value ?? [];
    }

    public IReadOnlyList<ScenarioType> AdjectiveScenarioTypes
    {
        get => _adjectiveScenarioTypes;
        init => _adjectiveScenarioTypes = value ?? [];
    }

    public IReadOnlyList<ScenarioType> PrepositionScenarioTypes
    {
        get => _prepositionScenarioTypes;
        init => _prepositionScenarioTypes = value ?? [];
    }

    public IReadOnlyList<ScenarioType> NumeralScenarioTypes
    {
        get => _numeralScenarioTypes;
        init => _numeralScenarioTypes = value ?? [];
    }

    /// <summary>Topics to practice; empty means all topics (including words without a topic).</summary>
    public IReadOnlyList<string> Topics
    {
        get => _topics;
        init => _topics = value ?? [];
    }

    /// <summary>
    /// Which new scenarios these settings were already offered; 0 for files from before the imperfect. Whoever saves
    /// settings the user chose sets it to <see cref="CurrentScenariosVersion"/>, so that a scenario turned off stays off.
    /// </summary>
    public int ScenariosVersion { get => _scenariosVersion; init => _scenariosVersion = value; }

    public SessionOrder Order { get; init; } = SessionOrder.LeastLearned;
    public Direction Direction { get; init; } = Direction.Mixed;

    /// <summary>
    /// How many words may be met for the first time in one day; null for no limit. Meeting thirty
    /// words in an evening mostly buys thirty words to forget, so the cap keeps a session mostly
    /// review, which is the part that makes a word stick.
    /// </summary>
    public int? NewWordsPerDay
    {
        get => _newWordsPerDay;
        init => _newWordsPerDay = value is < 0 ? 0 : value;
    }

    public bool Includes(LearnUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        var kindIncluded = unit.Kind switch
        {
            WordKind.Noun => IncludeNouns,
            WordKind.Verb => IncludeVerbs,
            WordKind.Adjective => IncludeAdjectives,
            WordKind.Preposition => IncludePrepositions,
            WordKind.Numeral => IncludeNumerals,
            _ => false
        };
        // Numerals have no topics, so the topic filter does not apply to them.
        return kindIncluded && (Topics.Count == 0 || unit.Kind == WordKind.Numeral || Topics.Any(unit.HasTopic));
    }

    public IReadOnlyList<ScenarioType> ScenarioTypesFor(WordKind kind) => kind switch
    {
        WordKind.Noun => NounScenarioTypes,
        WordKind.Verb => VerbScenarioTypes,
        WordKind.Adjective => AdjectiveScenarioTypes,
        WordKind.Preposition => PrepositionScenarioTypes,
        WordKind.Numeral => NumeralScenarioTypes,
        _ => []
    };

    /// <summary>
    /// Turns on the scenarios added since these settings were saved, once. Each joins only settings that already
    /// practice the same skill: someone who turned off every endings drill has said they don't want one, and doesn't
    /// get the imperfect's. Returns this instance when it is up to date.
    /// </summary>
    public SessionSettings Upgraded()
    {
        if (ScenariosVersion >= CurrentScenariosVersion)
        {
            return this;
        }
        IEnumerable<ScenarioType> types = VerbScenarioTypes;
        // One step per version, each gated on its own number, so a later version's step runs for files saved at 1.
        if (ScenariosVersion < 1)
        {
            types = types.Union(AddedInVersion1.Where(a => a.Alike.Any(VerbScenarioTypes.Contains)).Select(a => a.Added));
        }
        return this with
        {
            VerbScenarioTypes = types.ToList(),
            ScenariosVersion = CurrentScenariosVersion
        };
    }

    /// <summary>
    /// Upgrades settings read from a file, so that every reader (the app, and the phone's reminder, which reads the
    /// file on its own) sees the same scenarios.
    /// </summary>
    void IJsonOnDeserialized.OnDeserialized()
    {
        var upgraded = Upgraded();
        _verbScenarioTypes = upgraded.VerbScenarioTypes;
        _scenariosVersion = upgraded.ScenariosVersion;
    }

    /// <summary>
    /// Drops topics the library no longer has and uses the library's spelling.
    /// Returns this instance when nothing changed.
    /// </summary>
    public SessionSettings WithTopicsFrom(IReadOnlyList<string> libraryTopics)
    {
        ArgumentNullException.ThrowIfNull(libraryTopics);
        var valid = Topics
            .Select(t => libraryTopics.FirstOrDefault(l => SameTopic(l, t)))
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return valid.SequenceEqual(Topics) ? this : this with { Topics = valid };
    }

    /// <summary>Follows a topic rename. Returns this instance when the topic is not selected.</summary>
    public SessionSettings WithTopicRenamed(string oldName, string newName) =>
        Topics.Any(t => SameTopic(t, oldName))
            ? this with { Topics = Topics.Select(t => SameTopic(t, oldName) ? newName : t).ToList() }
            : this;

    private static bool SameTopic(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
