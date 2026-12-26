using System.Text.Json.Serialization;

namespace Spanish.Core;

public record ValidationError(string Field, string Message);

public class LibraryValidationException(IReadOnlyList<ValidationError> errors)
    : Exception(string.Join(" ", errors.Select(e => e.Message)))
{
    public IReadOnlyList<ValidationError> Errors { get; } = errors;
}

public class LearnLibrary : IJsonOnDeserialized
{
    /// <summary>Raise it, here and in the starter library.json, when translations are added to the starter words.</summary>
    public const int CurrentTranslationsVersion = 1;

    /// <summary>Which starter translations this library already took over; 0 for files older than the version.</summary>
    public int TranslationsVersion { get; set; }

    /// <summary>Raise it, here and in the starter library.json, when verbs gain a tense the existing ones should get.</summary>
    public const int CurrentFormsVersion = 1;

    /// <summary>Which verb tenses this library already had filled in; 0 for files from before the imperfect.</summary>
    public int FormsVersion { get; set; }

    /// <summary>How the app brings a saved library up to date with the starter data when it loads it.</summary>
    public static SeedUpgrade<LearnLibrary> StarterUpgrade { get; } =
        new(library => library.NeedsUpgrade, (library, starter) => library.UpgradeFrom(starter));

    /// <summary>Whether the starter data has something this library still lacks; see <see cref="UpgradeFrom"/>.</summary>
    [JsonIgnore]
    public bool NeedsUpgrade => TranslationsVersion < CurrentTranslationsVersion || FormsVersion < CurrentFormsVersion;

    // Setters replace null (possible in hand-edited JSON) with an empty value.
    private List<Noun> _nouns = [];
    public List<Noun> Nouns { get => _nouns; set => _nouns = value ?? []; }
    private List<Verb> _verbs = [];
    public List<Verb> Verbs { get => _verbs; set => _verbs = value ?? []; }
    private List<Adjective> _adjectives = [];
    public List<Adjective> Adjectives { get => _adjectives; set => _adjectives = value ?? []; }
    private List<Preposition> _prepositions = [];
    public List<Preposition> Prepositions { get => _prepositions; set => _prepositions = value ?? []; }
    private List<string> _topics = [];
    public List<string> Topics { get => _topics; set => _topics = value ?? []; }

    /// <summary>The built-in numerals. They are not stored; only their <see cref="NumeralProgress"/> is.</summary>
    [JsonIgnore]
    public IReadOnlyList<Numeral> Numerals { get; } = Numeral.CreateBuiltIn();

    /// <summary>
    /// The progress of the practiced numerals by category name, for storing. Setting it replaces the progress of
    /// every numeral; unknown categories (e.g. a typo in a hand-edited file) are ignored rather than making the
    /// whole file unreadable.
    /// </summary>
    public IReadOnlyDictionary<string, Dictionary<ScenarioType, LearnProgress>> NumeralProgress
    {
        get => Numerals.Where(n => n.Progress.Count > 0).ToDictionary(n => n.Category.ToString(), n => n.Progress);
        set
        {
            foreach (var numeral in Numerals)
            {
                var category = numeral.Category.ToString();
                // Null (possible in hand-edited JSON) means no progress.
                numeral.Progress = value?
                    .FirstOrDefault(p => string.Equals(p.Key, category, StringComparison.OrdinalIgnoreCase))
                    .Value ?? [];
            }
        }
    }

    /// <summary>The user's words, which can be edited and put into topics.</summary>
    [JsonIgnore]
    public IEnumerable<LearnUnit> Words => Nouns.Cast<LearnUnit>().Concat(Verbs).Concat(Adjectives).Concat(Prepositions);

    /// <summary>The words practiced with linked nouns.</summary>
    private IEnumerable<NounLinkedUnit> NounLinkedWords => Words.OfType<NounLinkedUnit>();

    /// <summary>Everything that can be practiced: the words and the built-in numerals.</summary>
    [JsonIgnore]
    public IEnumerable<LearnUnit> Units => Words.Concat(Numerals);

    /// <summary>Removes null entries a hand-edited file may contain (e.g. <c>"Topics": [null]</c>).</summary>
    public void OnDeserialized()
    {
        Nouns.RemoveAll(n => n is null);
        Verbs.RemoveAll(v => v is null);
        Adjectives.RemoveAll(a => a is null);
        Prepositions.RemoveAll(p => p is null);
        Topics.RemoveAll(t => t is null);
        foreach (var unit in Units)
        {
            unit.Topics.RemoveAll(t => t is null);
            RemoveNullProgress(unit.Progress);
        }
        foreach (var verb in Verbs)
        {
            verb.PresentConjugations = verb.PresentConjugations.Select(f => f ?? string.Empty).ToArray();
            verb.PreteriteConjugations = verb.PreteriteConjugations.Select(f => f ?? string.Empty).ToArray();
            verb.ImperfectConjugations = verb.ImperfectConjugations.Select(f => f ?? string.Empty).ToArray();
            RemoveNullProgress(verb.IrregularProgress);
        }
        foreach (var linked in NounLinkedWords)
        {
            // Links to nouns that are not in the file cannot be practiced.
            NormalizeLinks(linked);
        }
    }

    /// <summary>Drops the null progress and answers a hand-edited file may contain.</summary>
    private static void RemoveNullProgress(Dictionary<ScenarioType, LearnProgress> store)
    {
        foreach (var type in store.Where(p => p.Value is null).Select(p => p.Key).ToList())
        {
            store.Remove(type);
        }
        foreach (var progress in store.Values)
        {
            progress.Recent.RemoveAll(r => r is null);
        }
    }

    /// <summary>
    /// Takes over the translations <paramref name="starter"/> gained since this library was created from it. Only
    /// adds: a word keeps its own translations and progress, and one the user gave another meaning is left alone.
    /// </summary>
    public void AddMissingTranslations(LearnLibrary starter)
    {
        ArgumentNullException.ThrowIfNull(starter);
        var starters = starter.Words.ToLookup(w => (w.Kind, w.BaseValue.Trim().ToLowerInvariant()));
        foreach (var word in Words)
        {
            var match = starters[(word.Kind, word.BaseValue.Trim().ToLowerInvariant())].FirstOrDefault();
            if (match is not null
                && match.TranslationAlternatives.Intersect(word.TranslationAlternatives, StringComparer.OrdinalIgnoreCase).Any())
            {
                word.AddTranslations(match.WrittenTranslations);
            }
        }
        TranslationsVersion = CurrentTranslationsVersion;
    }

    /// <summary>Takes over from <paramref name="starter"/> whatever <see cref="NeedsUpgrade"/> found missing.</summary>
    public void UpgradeFrom(LearnLibrary starter)
    {
        ArgumentNullException.ThrowIfNull(starter);
        if (TranslationsVersion < CurrentTranslationsVersion)
        {
            AddMissingTranslations(starter);
        }
        if (FormsVersion < CurrentFormsVersion)
        {
            AddMissingImperfect(starter);
        }
    }

    private static readonly HashSet<string> CompoundsOfVer = ["prever", "entrever", "rever", "antever"];

    /// <summary>
    /// Fills in the imperfect of the verbs that have none, so that a library from before the tense can practice it.
    /// A starter verb takes the starter's forms, which is how ser, ir and ver get theirs; any other infinitive of
    /// letters alone takes the forms the rules give. Left empty, for the user to fill in: a phrase (ir a comer, ser/estar),
    /// where the rules would conjugate the last letters; a word without -ar, -er or -ir; and the compounds of ver
    /// (prever: preveía), which keep ver's e. An imperfect with any form filled in is the user's and is never touched.
    /// </summary>
    /// <remarks>
    /// Does nothing, and leaves the library out of date, when <paramref name="starter"/> has no verbs: without it ser,
    /// ir and ver would get the regular forms, and a later load with the real starter could no longer put that right.
    /// </remarks>
    public void AddMissingImperfect(LearnLibrary starter)
    {
        ArgumentNullException.ThrowIfNull(starter);
        if (starter.Verbs.Count == 0)
        {
            return;
        }
        var starters = starter.Verbs.ToLookup(v => v.BaseValue.Trim().ToLowerInvariant());
        foreach (var verb in Verbs.Where(v => v.ImperfectConjugations.All(string.IsNullOrWhiteSpace)))
        {
            var word = verb.BaseValue.Trim().ToLowerInvariant();
            IReadOnlyList<string>? forms = starters[word].Select(s => s.ImperfectConjugations).FirstOrDefault(Verb.IsComplete);
            if (forms is null && word.All(char.IsLetter) && !CompoundsOfVer.Contains(word))
            {
                forms = VerbFormSuggester.Suggest(word)?.Imperfect;
            }
            if (forms is not null)
            {
                verb.ImperfectConjugations = [..forms];
            }
        }
        FormsVersion = CurrentFormsVersion;
    }

    /// <summary>The nouns <paramref name="unit"/> is linked to, in link order.</summary>
    public IReadOnlyList<Noun> LinkedNounsOf(NounLinkedUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return unit.LinkedNouns.Select(FindNoun).OfType<Noun>().ToList();
    }

    /// <summary>Validates a new unit (<paramref name="existing"/> null) or an edit of <paramref name="existing"/>.</summary>
    public IReadOnlyList<ValidationError> Validate(LearnUnit candidate, LearnUnit? existing = null)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (candidate is Numeral)
        {
            return [new(nameof(LearnUnit.BaseValue), Numeral.BuiltInMessage)];
        }
        var errors = new List<ValidationError>();

        if (string.IsNullOrWhiteSpace(candidate.BaseValue))
        {
            errors.Add(new(nameof(LearnUnit.BaseValue), "Enter the Spanish word."));
        }
        else if (Words.Any(u => u.Kind == candidate.Kind && !ReferenceEquals(u, existing) && SameWord(u.BaseValue, candidate.BaseValue)))
        {
            errors.Add(new(nameof(LearnUnit.BaseValue), $"\"{candidate.BaseValue.Trim()}\" is already in your library."));
        }

        if (candidate.TranslationAlternatives.Count == 0)
        {
            errors.Add(new(nameof(LearnUnit.Translation), "Enter the English translation."));
        }

        var unknown = candidate.Topics.Where(t => !Topics.Contains(t, StringComparer.OrdinalIgnoreCase)).ToList();
        if (unknown.Count > 0)
        {
            errors.Add(new(nameof(LearnUnit.Topics), $"Unknown topic: {string.Join(", ", unknown)}."));
        }

        if (candidate is Verb verb)
        {
            AddConjugationError(errors, nameof(Verb.PresentConjugations), verb.PresentConjugations, "present");
            AddConjugationError(errors, nameof(Verb.PreteriteConjugations), verb.PreteriteConjugations, "preterite");
            AddConjugationError(errors, nameof(Verb.ImperfectConjugations), verb.ImperfectConjugations, "imperfect");
        }

        if (candidate is NounLinkedUnit linked)
        {
            var unknownNouns = linked.LinkedNouns
                .Where(n => !string.IsNullOrWhiteSpace(n) && FindNoun(n) is null)
                .ToList();
            if (unknownNouns.Count > 0)
            {
                errors.Add(new(nameof(NounLinkedUnit.LinkedNouns), $"Unknown noun: {string.Join(", ", unknownNouns)}."));
            }
        }

        return errors;
    }

    /// <summary>Adds <paramref name="candidate"/> or copies its content into <paramref name="existing"/>.</summary>
    /// <exception cref="LibraryValidationException">The candidate is not valid.</exception>
    public void Save(LearnUnit candidate, LearnUnit? existing = null)
    {
        var errors = Validate(candidate, existing);
        if (errors.Count > 0)
        {
            throw new LibraryValidationException(errors);
        }

        if (candidate is NounLinkedUnit linking)
        {
            NormalizeLinks(linking);
        }

        if (existing is not null)
        {
            if (existing.Kind != candidate.Kind)
            {
                throw new ArgumentException("The edited unit must be of the same kind.", nameof(existing));
            }
            var oldBaseValue = existing.BaseValue;
            existing.CopyContentFrom(candidate);
            existing.BaseValue = existing.BaseValue.Trim();
            if (existing is Noun noun)
            {
                RenameNounLinks(noun, oldBaseValue);
            }
            return;
        }

        candidate.BaseValue = candidate.BaseValue.Trim();
        switch (candidate)
        {
            case Noun noun:
                Nouns.Add(noun);
                break;
            case Verb verb:
                Verbs.Add(verb);
                break;
            case Adjective adjective:
                Adjectives.Add(adjective);
                break;
            case Preposition preposition:
                Prepositions.Add(preposition);
                break;
            default:
                throw new ArgumentException($"Unsupported unit type {candidate.GetType().Name}.", nameof(candidate));
        }
    }

    /// <summary>Removes a word; built-in numerals are never removed.</summary>
    public bool Remove(LearnUnit unit) => unit switch
    {
        Noun noun => RemoveNoun(noun),
        Verb verb => Verbs.Remove(verb),
        Adjective adjective => Adjectives.Remove(adjective),
        Preposition preposition => Prepositions.Remove(preposition),
        _ => false
    };

    private bool RemoveNoun(Noun noun)
    {
        if (!Nouns.Remove(noun))
        {
            return false;
        }
        // Another noun may still carry the name (duplicates in a hand-edited file).
        if (FindNoun(noun.BaseValue) is null)
        {
            foreach (var linked in NounLinkedWords)
            {
                linked.LinkedNouns.RemoveAll(n => SameWord(n, noun.BaseValue));
            }
        }
        return true;
    }

    /// <summary>
    /// Keeps noun links pointing at a noun whose Spanish word was edited. Like removing, it leaves the
    /// links alone while another noun still has the old name (duplicates in a hand-edited file).
    /// </summary>
    private void RenameNounLinks(Noun renamed, string oldName)
    {
        var newName = renamed.BaseValue;
        if (string.Equals(oldName, newName, StringComparison.Ordinal)
            || Nouns.Any(n => !ReferenceEquals(n, renamed) && SameWord(n.BaseValue, oldName)))
        {
            return;
        }
        foreach (var linked in NounLinkedWords)
        {
            linked.LinkedNouns = linked.LinkedNouns.Select(n => SameWord(n, oldName) ? newName : n).ToList();
        }
    }

    /// <summary>Keeps only links to nouns in the library, once each and in the noun's own spelling.</summary>
    private void NormalizeLinks(NounLinkedUnit unit) =>
        unit.LinkedNouns = unit.LinkedNouns
            .Select(FindNoun)
            .OfType<Noun>()
            .Select(n => n.BaseValue)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>
    /// Whether <paramref name="unit"/> can be practiced as <paramref name="type"/> with this library's words,
    /// e.g. a pair needs a linked noun that is in the library.
    /// </summary>
    public bool CanPractice(LearnUnit unit, ScenarioType type)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return unit.CanPractice(type) && (unit, type) switch
        {
            (NounLinkedUnit linked, ScenarioType.PairWithNoun) => LinkedNounsOf(linked).Any(linked.CanPairWith),
            _ => true
        };
    }

    private Noun? FindNoun(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : Nouns.FirstOrDefault(n => SameWord(n.BaseValue, name));

    /// <exception cref="LibraryValidationException">The name is empty or already used.</exception>
    public void AddTopic(string name)
    {
        var trimmed = ValidateTopicName(name, except: null);
        Topics.Add(trimmed);
    }

    /// <exception cref="LibraryValidationException">The new name is empty or already used.</exception>
    public void RenameTopic(string oldName, string newName)
    {
        var index = IndexOfTopic(oldName);
        var trimmed = ValidateTopicName(newName, except: Topics[index]);
        var current = Topics[index];
        Topics[index] = trimmed;
        foreach (var unit in Words)
        {
            unit.Topics = unit.Topics.Select(t => SameWord(t, current) ? trimmed : t).ToList();
        }
    }

    public void RemoveTopic(string name)
    {
        var index = IndexOfTopic(name);
        var current = Topics[index];
        Topics.RemoveAt(index);
        foreach (var unit in Words)
        {
            unit.Topics.RemoveAll(t => SameWord(t, current));
        }
    }

    /// <exception cref="ArgumentException">The topic does not exist, or the unit is a numeral (numerals have no topics).</exception>
    public void SetTopicMembership(string topic, LearnUnit unit, bool isMember)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (unit is Numeral)
        {
            throw new ArgumentException("Numerals have no topics.", nameof(unit));
        }
        var name = Topics[IndexOfTopic(topic)];
        if (isMember && !unit.HasTopic(name))
        {
            unit.Topics.Add(name);
        }
        else if (!isMember)
        {
            unit.Topics.RemoveAll(t => SameWord(t, name));
        }
    }

    private static void AddConjugationError(List<ValidationError> errors, string field, string[] forms, string tense)
    {
        var filled = forms.Count(f => !string.IsNullOrWhiteSpace(f));
        if (forms.Length != Verb.PersonCount || (filled > 0 && filled < Verb.PersonCount))
        {
            errors.Add(new(field, $"Fill in all {Verb.PersonCount} {tense} forms or leave them all empty."));
        }
    }

    private string ValidateTopicName(string name, string? except)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new LibraryValidationException([new("Topic", "Enter a topic name.")]);
        }
        if (Topics.Any(t => SameWord(t, trimmed) && (except is null || !SameWord(t, except))))
        {
            throw new LibraryValidationException([new("Topic", $"Topic \"{trimmed}\" already exists.")]);
        }
        return trimmed;
    }

    private int IndexOfTopic(string name)
    {
        var index = Topics.FindIndex(t => SameWord(t, name));
        if (index < 0)
        {
            throw new ArgumentException($"Topic \"{name}\" does not exist.", nameof(name));
        }
        return index;
    }

    private static bool SameWord(string a, string b) =>
        string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}
