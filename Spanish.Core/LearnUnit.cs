using System.Text;
using System.Text.Json.Serialization;

namespace Spanish.Core;

public abstract class LearnUnit
{
    // Setters replace null (possible in hand-edited JSON) with an empty value.
    private string _baseValue = string.Empty;
    private string _translation = string.Empty;
    private List<string> _topics = [];
    private Dictionary<ScenarioType, LearnProgress> _progress = [];

    /// <summary>The spanish word. For verbs the infinitive.</summary>
    public string BaseValue { get => _baseValue; set => _baseValue = value ?? string.Empty; }

    /// <summary>English translation; alternatives are separated by a semicolon.</summary>
    public string Translation { get => _translation; set => _translation = value ?? string.Empty; }

    public List<string> Topics { get => _topics; set => _topics = value ?? []; }

    public Dictionary<ScenarioType, LearnProgress> Progress { get => _progress; set => _progress = value ?? []; }

    /// <summary>The translations as written, for display, e.g. "city, town". Keeps the
    /// disambiguating hints: the prompt is where they do their work.</summary>
    [JsonIgnore]
    public string TranslationDisplay => string.Join(", ", WrittenTranslations);

    [JsonIgnore]
    public abstract WordKind Kind { get; }

    [JsonIgnore]
    public abstract IReadOnlyList<ScenarioType> SupportedScenarios { get; }

    /// <summary>The translations as written, hints included; <see cref="TranslationDisplay"/> joins them.</summary>
    [JsonIgnore]
    internal IReadOnlyList<string> WrittenTranslations =>
        Translation.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Every answer that counts. A translation may carry a hint saying which sense is meant
    /// ("short (length)", "fish (food)"), and the prompt shows it when going the other way. Nobody
    /// types the bracket, so the plain word counts too. The written form stays first, because that
    /// is the one shown back when the answer was wrong.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<string> TranslationAlternatives
    {
        get
        {
            var written = WrittenTranslations;
            List<string> accepted = [..written];
            foreach (var translation in written)
            {
                var plain = WithoutHint(translation);
                if (plain.Length > 0 && !accepted.Contains(plain, StringComparer.OrdinalIgnoreCase))
                {
                    accepted.Add(plain);
                }
            }

            return accepted;
        }
    }

    /// <summary>
    /// Appends those of <paramref name="translations"/> that aren't accepted yet, with or without their hint. What is
    /// already there stays first and as written.
    /// </summary>
    internal void AddTranslations(IEnumerable<string> translations)
    {
        foreach (var translation in translations)
        {
            var accepted = TranslationAlternatives;
            if (!accepted.Contains(translation, StringComparer.OrdinalIgnoreCase)
                && !accepted.Contains(WithoutHint(translation), StringComparer.OrdinalIgnoreCase))
            {
                Translation = $"{Translation.TrimEnd(' ', ';')}; {translation}";
            }
        }
    }

    /// <summary>The translation without its bracketed hint, or empty when it carried none.</summary>
    private static string WithoutHint(string translation)
    {
        if (!translation.Contains('('))
        {
            return string.Empty;
        }

        var kept = new StringBuilder(translation.Length);
        var depth = 0;
        foreach (var c in translation)
        {
            if (c == '(')
            {
                depth++;
            }
            else if (c == ')')
            {
                depth = Math.Max(0, depth - 1);
            }
            else if (depth == 0)
            {
                kept.Append(c);
            }
        }

        return string.Join(' ', kept.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    /// <summary>Average index of the practiced scenarios, or null when nothing was practiced yet.</summary>
    [JsonIgnore]
    public double? OverallIndex
    {
        get
        {
            // A tense practiced in parts is still one scenario, so it weighs no more than the others.
            var indexes = ProgressTypes.Select(t => LearnProgress.IndexOf(ProgressFor(t))).OfType<double>().ToList();
            return indexes.Count == 0 ? null : indexes.Average();
        }
    }

    /// <summary>Whether the word has never been answered, in any scenario.</summary>
    [JsonIgnore]
    public bool IsNew => AllProgress.All(p => p.Attempts == 0);

    /// <summary>
    /// When the word was first answered, in any scenario; null when it never was, and for a word
    /// answered before this app started keeping the date.
    /// </summary>
    [JsonIgnore]
    public DateTime? FirstSeen => AllProgress.Select(p => p.FirstSeen).Where(d => d is not null).Min();

    /// <summary>Every progress the word keeps, whichever scenario and part it belongs to.</summary>
    [JsonIgnore]
    public virtual IEnumerable<LearnProgress> AllProgress => Progress.Values;

    /// <summary>The scenarios the word keeps any progress for.</summary>
    [JsonIgnore]
    public virtual IEnumerable<ScenarioType> ProgressTypes => Progress.Keys;

    /// <summary>The parts <paramref name="type"/> is practiced in, each with its own progress.</summary>
    public virtual IReadOnlyList<ConjugationPart> PartsOf(ScenarioType type) => [ConjugationPart.All];

    public LearnProgress? GetProgress(ScenarioType type, ConjugationPart part = ConjugationPart.All) =>
        ProgressOf(part).GetValueOrDefault(type);

    /// <summary>The progress kept for <paramref name="type"/>, in every part.</summary>
    public virtual IEnumerable<LearnProgress> ProgressFor(ScenarioType type) =>
        GetProgress(type) is { } progress ? [progress] : [];

    /// <summary>Where the progress of <paramref name="part"/> is kept.</summary>
    protected virtual Dictionary<ScenarioType, LearnProgress> ProgressOf(ConjugationPart part) => Progress;

    public void RecordAnswer(ScenarioType type, bool correct, DateTime at, ConjugationPart part = ConjugationPart.All)
    {
        var store = ProgressOf(part);
        if (!store.TryGetValue(type, out var progress))
        {
            progress = new LearnProgress();
            store[type] = progress;
        }
        progress.Record(correct, at);
    }

    public bool HasTopic(string topic) => Topics.Contains(topic, StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the unit supports the scenario type and has all the data it needs.</summary>
    public bool CanPractice(ScenarioType type) => SupportedScenarios.Contains(type) && HasDataFor(type);

    protected virtual bool HasDataFor(ScenarioType type) => type switch
    {
        ScenarioType.Card or ScenarioType.Fill => TranslationAlternatives.Count > 0,
        _ => true
    };

    /// <summary>Copies the editable content (not the progress) from another unit of the same kind.</summary>
    public virtual void CopyContentFrom(LearnUnit other)
    {
        ArgumentNullException.ThrowIfNull(other);
        BaseValue = other.BaseValue;
        Translation = other.Translation;
        Topics = [..other.Topics];
    }
}

public class Noun : LearnUnit
{
    private static readonly ScenarioType[] Scenarios =
        [ScenarioType.Card, ScenarioType.Fill, ScenarioType.Gender, ScenarioType.Plural];

    public Gender Gender { get; set; }
    private string _pluralValue = string.Empty;
    public string PluralValue { get => _pluralValue; set => _pluralValue = value ?? string.Empty; }

    /// <summary>
    /// A feminine noun starting with a stressed a takes el in the singular (el agua, las aguas).
    /// Adjectives still agree in the feminine: el agua fría. Ignored for masculine nouns.
    /// </summary>
    public bool TakesElInSingular { get; set; }

    public override WordKind Kind => WordKind.Noun;
    public override IReadOnlyList<ScenarioType> SupportedScenarios => Scenarios;

    [JsonIgnore]
    public Article SingularArticle => Gender == Gender.Masculine || TakesElInSingular ? Article.El : Article.La;

    [JsonIgnore]
    public Article PluralArticle => Gender == Gender.Masculine ? Article.Los : Article.Las;

    protected override bool HasDataFor(ScenarioType type) => type switch
    {
        ScenarioType.Plural => !string.IsNullOrWhiteSpace(PluralValue),
        _ => base.HasDataFor(type)
    };

    public override void CopyContentFrom(LearnUnit other)
    {
        base.CopyContentFrom(other);
        var noun = (Noun)other;
        Gender = noun.Gender;
        PluralValue = noun.PluralValue;
        TakesElInSingular = noun.TakesElInSingular;
    }
}

public class Verb : LearnUnit
{
    public const int PersonCount = 5;

    private static readonly ScenarioType[] Scenarios =
    [
        ScenarioType.Card, ScenarioType.Fill, ScenarioType.Present, ScenarioType.Preterite, ScenarioType.Gerund,
        ScenarioType.PresentEndings, ScenarioType.PreteriteEndings, ScenarioType.Imperfect, ScenarioType.ImperfectEndings
    ];

    /// <summary>Maps each subject to its index in the conjugation arrays.</summary>
    public static readonly IReadOnlyDictionary<string, int> ConjugationsDefinitions = new Dictionary<string, int>
    {
        {"Yo", 0},
        {"Tú", 1},
        {"Él", 2},
        {"Ella", 2},
        {"Usted", 2},
        {"Nosotros", 3},
        {"Nosotras", 3},
        {"Ellos", 4},
        {"Ellas", 4},
        {"Ustedes", 4},
    };

    /// <summary>Display label for each conjugation index.</summary>
    public static readonly IReadOnlyList<string> PersonLabels =
        ["yo", "tú", "él / ella / usted", "nosotros / nosotras", "ellos / ellas / ustedes"];

    private string[] _presentConjugations = EmptyConjugations();
    public string[] PresentConjugations { get => _presentConjugations; set => _presentConjugations = value ?? EmptyConjugations(); }
    private string[] _preteriteConjugations = EmptyConjugations();
    public string[] PreteriteConjugations { get => _preteriteConjugations; set => _preteriteConjugations = value ?? EmptyConjugations(); }
    private string[] _imperfectConjugations = EmptyConjugations();
    public string[] ImperfectConjugations { get => _imperfectConjugations; set => _imperfectConjugations = value ?? EmptyConjugations(); }
    private string _nonPersonalGerund = string.Empty;
    public string NonPersonalGerund { get => _nonPersonalGerund; set => _nonPersonalGerund = value ?? string.Empty; }

    // The setter replaces null (possible in hand-edited JSON) with an empty dictionary.
    private Dictionary<ScenarioType, LearnProgress> _irregularProgress = [];

    /// <summary>
    /// The progress of the persons that break the rule, in a tense where the others follow it (puedo, puedes, puede,
    /// pueden); <see cref="LearnUnit.Progress"/> keeps the ones that follow it (podemos). Kept apart because getting
    /// podemos right says nothing about puedo.
    /// </summary>
    public Dictionary<ScenarioType, LearnProgress> IrregularProgress
    {
        get => _irregularProgress;
        set => _irregularProgress = value ?? [];
    }

    public override WordKind Kind => WordKind.Verb;
    public override IReadOnlyList<ScenarioType> SupportedScenarios => Scenarios;

    public override IEnumerable<LearnProgress> AllProgress => Progress.Values.Concat(IrregularProgress.Values);

    public override IEnumerable<ScenarioType> ProgressTypes => Progress.Keys.Union(IrregularProgress.Keys);

    /// <summary>
    /// Both parts. The irregular part is included even when the verb's forms were since edited and the tense is no
    /// longer split: those answers were still given, and the part comes back if the tense is split again.
    /// </summary>
    public override IEnumerable<LearnProgress> ProgressFor(ScenarioType type) =>
        base.ProgressFor(type).Concat(IrregularProgress.TryGetValue(type, out var irregular) ? [irregular] : []);

    /// <summary>Typing one form is split by part; the endings drill asks every person at once, so it is not.</summary>
    public override IReadOnlyList<ConjugationPart> PartsOf(ScenarioType type) => type switch
    {
        ScenarioType.Present => VerbFamilies.PartsOf(this, VerbTense.Present),
        ScenarioType.Preterite => VerbFamilies.PartsOf(this, VerbTense.Preterite),
        ScenarioType.Imperfect => VerbFamilies.PartsOf(this, VerbTense.Imperfect),
        _ => base.PartsOf(type)
    };

    /// <summary>The stored forms of <paramref name="tense"/>.</summary>
    public string[] ConjugationsOf(VerbTense tense) => tense switch
    {
        VerbTense.Present => PresentConjugations,
        VerbTense.Preterite => PreteriteConjugations,
        VerbTense.Imperfect => ImperfectConjugations,
        _ => throw new ArgumentOutOfRangeException(nameof(tense), tense, null)
    };

    protected override Dictionary<ScenarioType, LearnProgress> ProgressOf(ConjugationPart part) =>
        part == ConjugationPart.Irregular ? IrregularProgress : Progress;

    public static string[] EmptyConjugations() => Enumerable.Repeat(string.Empty, PersonCount).ToArray();

    public static bool IsComplete(string[] conjugations) =>
        conjugations.Length == PersonCount && conjugations.All(c => !string.IsNullOrWhiteSpace(c));

    protected override bool HasDataFor(ScenarioType type) => type switch
    {
        ScenarioType.Present or ScenarioType.PresentEndings => IsComplete(PresentConjugations),
        ScenarioType.Preterite or ScenarioType.PreteriteEndings => IsComplete(PreteriteConjugations),
        ScenarioType.Imperfect or ScenarioType.ImperfectEndings => IsComplete(ImperfectConjugations),
        ScenarioType.Gerund => !string.IsNullOrWhiteSpace(NonPersonalGerund),
        _ => base.HasDataFor(type)
    };

    public override void CopyContentFrom(LearnUnit other)
    {
        base.CopyContentFrom(other);
        var verb = (Verb)other;
        PresentConjugations = [..verb.PresentConjugations];
        PreteriteConjugations = [..verb.PreteriteConjugations];
        ImperfectConjugations = [..verb.ImperfectConjugations];
        NonPersonalGerund = verb.NonPersonalGerund;
    }
}

/// <summary>A word practiced together with nouns in the pair-with-noun scenario: adjectives and prepositions.</summary>
public abstract class NounLinkedUnit : LearnUnit
{
    // The setter replaces null (possible in hand-edited JSON) with an empty list.
    private List<string> _linkedNouns = [];
    /// <summary>Base values of the nouns this word is practiced with.</summary>
    public List<string> LinkedNouns { get => _linkedNouns; set => _linkedNouns = value ?? []; }

    /// <summary>Whether the pair-with-noun scenario can use <paramref name="noun"/>, one of the linked nouns.</summary>
    public virtual bool CanPairWith(Noun noun) => true;

    protected override bool HasDataFor(ScenarioType type) => type switch
    {
        ScenarioType.PairWithNoun => LinkedNouns.Count > 0,
        _ => base.HasDataFor(type)
    };

    public override void CopyContentFrom(LearnUnit other)
    {
        base.CopyContentFrom(other);
        LinkedNouns = [..((NounLinkedUnit)other).LinkedNouns];
    }
}

public class Adjective : NounLinkedUnit
{
    private static readonly ScenarioType[] Scenarios =
        [ScenarioType.Card, ScenarioType.Fill, ScenarioType.PairWithNoun];

    // Setters replace null (possible in hand-edited JSON) with an empty value.
    // An empty form means the regular form suggested by AdjectiveFormSuggester.
    private string _feminineValue = string.Empty;
    public string FeminineValue { get => _feminineValue; set => _feminineValue = value ?? string.Empty; }
    private string _masculinePluralValue = string.Empty;
    public string MasculinePluralValue { get => _masculinePluralValue; set => _masculinePluralValue = value ?? string.Empty; }
    private string _femininePluralValue = string.Empty;
    public string FemininePluralValue { get => _femininePluralValue; set => _femininePluralValue = value ?? string.Empty; }

    public override WordKind Kind => WordKind.Adjective;
    public override IReadOnlyList<ScenarioType> SupportedScenarios => Scenarios;

    /// <summary>The form agreeing with a noun of <paramref name="gender"/>; <see cref="LearnUnit.BaseValue"/> is the masculine singular.</summary>
    public string GetForm(Gender gender, bool plural)
    {
        var suggested = AdjectiveFormSuggester.Suggest(BaseValue, FeminineValue);
        return (gender, plural) switch
        {
            (Gender.Masculine, false) => BaseValue,
            (Gender.Feminine, false) => OrSuggested(FeminineValue, suggested.Feminine),
            (Gender.Masculine, true) => OrSuggested(MasculinePluralValue, suggested.MasculinePlural),
            _ => OrSuggested(FemininePluralValue, suggested.FemininePlural)
        };
    }

    public override void CopyContentFrom(LearnUnit other)
    {
        base.CopyContentFrom(other);
        var adjective = (Adjective)other;
        FeminineValue = adjective.FeminineValue;
        MasculinePluralValue = adjective.MasculinePluralValue;
        FemininePluralValue = adjective.FemininePluralValue;
    }

    private static string OrSuggested(string value, string suggested) =>
        string.IsNullOrWhiteSpace(value) ? suggested : value;
}

[JsonConverter(typeof(JsonStringEnumConverter<Gender>))]
public enum Gender
{
    Masculine,
    Feminine
}
