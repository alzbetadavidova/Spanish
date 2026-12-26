namespace Spanish.Core;

/// <summary>Which persons of a tense an exercise asks about.</summary>
public enum ConjugationPart
{
    /// <summary>Every person; the only part of a tense that is wholly regular or wholly irregular.</summary>
    All,

    /// <summary>The persons that follow the rule, of a tense where the others break it (podemos).</summary>
    Regular,

    /// <summary>The persons that break the rule, of a tense where the others follow it (puedo, puedes, puede, pueden).</summary>
    Irregular
}

/// <summary>
/// A group of verbs that break the rules in the same way, e.g. the o→ue stem change of poder, volver and dormir.
/// </summary>
/// <param name="Key">Identifies the family: verbs with the same key are alike.</param>
/// <param name="Description">How the family breaks the rules, with this verb's forms as the example.</param>
public sealed record VerbFamily(string Key, string Description);

/// <summary>
/// Works out from a verb's forms how its tenses break the rules, so that a verb is learned as one of a family
/// rather than form by form. Nothing is stored: a verb the user adds gets a family as soon as its forms are filled in.
/// </summary>
public static class VerbFamilies
{
    private const int Yo = 0, Tu = 1, El = 2, Nosotros = 3, Ellos = 4;

    /// <summary>The persons whose form changes with a stem change: all but nosotros.</summary>
    private static readonly int[] StemChangingPersons = [Yo, Tu, El, Ellos];

    /// <summary>Stem changes in the order they are tried; e→ie before e→i, so querer is not read as quirer.</summary>
    private static readonly (string From, string To)[] PresentStemChanges = [("e", "ie"), ("o", "ue"), ("u", "ue"), ("e", "i")];

    private static readonly (string From, string To)[] PreteriteStemChanges = [("e", "i"), ("o", "u")];

    /// <summary>The tense a conjugation scenario practices; null for the others (the gerund has no persons).</summary>
    public static VerbTense? TenseOf(ScenarioType type) => type switch
    {
        ScenarioType.Present or ScenarioType.PresentEndings => VerbTense.Present,
        ScenarioType.Preterite or ScenarioType.PreteriteEndings => VerbTense.Preterite,
        ScenarioType.Imperfect or ScenarioType.ImperfectEndings => VerbTense.Imperfect,
        _ => null
    };

    /// <summary>
    /// The persons (indexes into <see cref="Verb.PersonLabels"/>) whose form is not the one the rules give. Empty when
    /// the tense is regular, incomplete, or the verb is not an infinitive and so has no rule to break.
    /// </summary>
    public static IReadOnlyList<int> IrregularPersons(Verb verb, VerbTense tense)
    {
        ArgumentNullException.ThrowIfNull(verb);
        if (Forms(verb, tense) is not { } forms || Regular(verb, tense) is not { } regular)
        {
            return [];
        }
        return Enumerable.Range(0, Verb.PersonCount).Where(i => !Irregularities.MatchesRule(forms[i], regular[i])).ToList();
    }

    /// <summary>
    /// The parts a tense is practiced in: a tense that breaks the rule in some persons only is split, so that knowing
    /// podemos doesn't count as knowing puedo. Any other tense is practiced as a whole.
    /// </summary>
    public static IReadOnlyList<ConjugationPart> PartsOf(Verb verb, VerbTense tense)
    {
        var irregular = IrregularPersons(verb, tense).Count;
        return irregular is > 0 and < Verb.PersonCount ? [ConjugationPart.Regular, ConjugationPart.Irregular] : [ConjugationPart.All];
    }

    /// <summary>The persons a part asks about.</summary>
    public static IReadOnlyList<int> PersonsOf(Verb verb, VerbTense tense, ConjugationPart part)
    {
        if (part == ConjugationPart.All)
        {
            return Enumerable.Range(0, Verb.PersonCount).ToList();
        }
        var irregular = IrregularPersons(verb, tense);
        return part == ConjugationPart.Irregular
            ? irregular
            : Enumerable.Range(0, Verb.PersonCount).Except(irregular).ToList();
    }

    /// <summary>
    /// The rule an exercise practices, e.g. "Preterite:ar" for the preterite of hablar or the podemos of poder; null
    /// when it practices something that breaks the rules, or no rule at all (not a conjugation, or not an infinitive).
    /// The scenario type is part of the rule, because typing one form and filling in all five endings are different skills.
    /// </summary>
    public static string? RuleOf(LearnUnit unit, ScenarioType type, ConjugationPart part)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (unit is not Verb verb || TenseOf(type) is not { } tense || part == ConjugationPart.Irregular
            || Forms(verb, tense) is null || ClassOf(verb, tense) is not { } verbClass)
        {
            return null;
        }
        // The regular part exists only where the tense is split; the whole tense follows the rule only when no person breaks it.
        var irregular = IrregularPersons(verb, tense).Count;
        var follows = part == ConjugationPart.Regular ? irregular is > 0 and < Verb.PersonCount : irregular == 0;
        return follows ? $"{type}:{verbClass}" : null;
    }

    /// <summary>
    /// How the tense breaks the rules, when it does so like other verbs do; null when it is regular or one of a kind
    /// (ser). The imperfect has no families: only ser (era), ir (iba) and ver (veía) break its rules, each its own way.
    /// </summary>
    public static VerbFamily? Of(Verb verb, VerbTense tense)
    {
        ArgumentNullException.ThrowIfNull(verb);
        if (tense == VerbTense.Imperfect
            || Forms(verb, tense) is not { } forms || Regular(verb, tense) is not { } regular
            || VerbFormSuggester.StemOf(verb.BaseValue) is not { } stem)
        {
            return null;
        }
        var lower = forms.Select(f => f.Trim().ToLowerInvariant()).ToArray();
        var irregular = IrregularPersons(verb, tense);
        if (irregular.Count == 0)
        {
            return null;
        }
        return tense == VerbTense.Present
            ? OfPresent(lower, regular, stem, irregular)
            : OfPreterite(verb, lower, regular, stem, irregular);
    }

    private static VerbFamily? OfPresent(string[] forms, IReadOnlyList<string> regular, string stem, IReadOnlyList<int> irregular)
    {
        if (irregular.SequenceEqual([Yo]))
        {
            return YoFamily(forms[Yo]) is var (key, what)
                ? new VerbFamily($"Present:yo-{key}", $"Only yo is irregular: it ends in {what} ({forms[Yo]})")
                : new VerbFamily("Present:yo", $"Only yo is irregular ({forms[Yo]})");
        }

        // A stem change: every person but nosotros, which keeps the stress off the stem.
        if (irregular.Contains(Nosotros))
        {
            return null;
        }
        foreach (var (from, to) in PresentStemChanges)
        {
            if (ChangeStem(stem, from, to) is not { } changed
                || !StemChangingPersons.Where(i => i != Yo).All(i => forms[i] == changed + EndingOf(regular[i], stem)))
            {
                continue;
            }

            var example = $"{forms[Yo]}, {forms[Tu]}, {forms[Nosotros]}";
            var change = $"Stem change {from}→{to} in every form except nosotros";
            var yo = forms[Yo];
            // seguir: sigu + o is spelled sigo, which is still the plain stem change.
            if (yo == changed + "o" || (changed.EndsWith("gu", StringComparison.Ordinal) && yo == changed[..^1] + "o"))
            {
                return new VerbFamily($"Present:{from}-{to}", $"{change} ({example})");
            }
            if (YoFamily(yo) is var (key, what))
            {
                return new VerbFamily($"Present:{from}-{to}+yo-{key}", $"{change}, and yo ends in {what} ({example})");
            }
            return null;
        }
        return null;
    }

    /// <summary>hago, pongo: (go, -go); parezco: (zco, -zco); null for any other yo.</summary>
    private static (string Key, string What)? YoFamily(string yo) =>
        yo.EndsWith("zco", StringComparison.Ordinal) ? ("zco", "-zco")
        : yo.EndsWith("go", StringComparison.Ordinal) ? ("go", "-go")
        : null;

    private static VerbFamily? OfPreterite(Verb verb, string[] forms, IReadOnlyList<string> regular, string stem,
        IReadOnlyList<int> irregular)
    {
        // tener: tuv + e, iste, o, imos, ieron. decir, traer: dij + eron.
        var strongStem = forms[Yo].EndsWith('e') ? forms[Yo][..^1] : null;
        if (strongStem is { Length: > 0 }
            && forms[Tu] == strongStem + "iste"
            && (forms[El] == strongStem + "o" || (strongStem.EndsWith('c') && forms[El] == strongStem[..^1] + "zo"))
            && forms[Nosotros] == strongStem + "imos")
        {
            if (forms[Ellos] == strongStem + "ieron")
            {
                return new VerbFamily("Preterite:strong",
                    $"New stem {strongStem}- with the endings -e, -iste, -o, -imos, -ieron and no accents ({forms[Yo]}, {forms[El]})");
            }
            if (strongStem.EndsWith('j') && forms[Ellos] == strongStem + "eron")
            {
                return new VerbFamily("Preterite:strong-j",
                    $"New stem {strongStem}- with the endings -e, -iste, -o, -imos, -eron and no accents ({forms[Yo]}, {forms[Ellos]})");
            }
        }

        // leer, oír: le + yó, yeron.
        if (irregular.Contains(El) && irregular.Contains(Ellos)
            && forms[El] == stem + "yó" && forms[Ellos] == stem + "yeron")
        {
            return new VerbFamily("Preterite:i-y", $"i becomes y in él and ellos ({forms[El]}, {forms[Ellos]})");
        }

        // pedir: pid + ió, ieron; dormir: durm + ió, ieron. Only -ir verbs change.
        if (irregular.SequenceEqual([El, Ellos]))
        {
            foreach (var (from, to) in PreteriteStemChanges)
            {
                if (ChangeStem(stem, from, to) is { } changed
                    && forms[El] == changed + EndingOf(regular[El], stem)
                    && forms[Ellos] == changed + EndingOf(regular[Ellos], stem))
                {
                    return new VerbFamily($"Preterite:{from}-{to}",
                        $"Stem change {from}→{to} in él and ellos only ({forms[El]}, {forms[Ellos]})");
                }
            }
        }

        // dar takes the -er/-ir endings; ver and dar write one-syllable forms without an accent.
        var erIr = VerbFormSuggester.Suggest(stem + "er")!.Preterite;
        if (forms.Select((f, i) => f == WithoutAccents(erIr[i])).All(same => same))
        {
            return ClassOf(verb, VerbTense.Preterite) == "ar"
                ? new VerbFamily("Preterite:ar-with-er-endings",
                    $"Takes the -er/-ir endings, without accents ({forms[Yo]}, {forms[El]})")
                : new VerbFamily("Preterite:no-accent", $"No accent on the one-syllable forms ({forms[Yo]}, {forms[El]})");
        }
        return null;
    }

    /// <summary>The stem with its last <paramref name="from"/> replaced (pod → pued), or null when it has none.</summary>
    private static string? ChangeStem(string stem, string from, string to)
    {
        var at = stem.LastIndexOf(from, StringComparison.Ordinal);
        return at < 0 ? null : stem[..at] + to + stem[(at + from.Length)..];
    }

    /// <summary>The ending of a regular form: hablas → as.</summary>
    private static string EndingOf(string regularForm, string stem) => regularForm[stem.Length..];

    private static string WithoutAccents(string form) =>
        form.Replace('á', 'a').Replace('é', 'e').Replace('í', 'i').Replace('ó', 'o').Replace('ú', 'u');

    /// <summary>
    /// The conjugation a rule belongs to: ar, er or ir in the present, where nosotros tells -er from -ir; ar or er-ir in
    /// the preterite and the imperfect, where they share their endings. Null when the word is not an infinitive.
    /// </summary>
    private static string? ClassOf(Verb verb, VerbTense tense)
    {
        var word = verb.BaseValue.Trim().ToLowerInvariant();
        if (VerbFormSuggester.StemOf(word) is null)
        {
            return null;
        }
        var ending = word[^2..] == "ír" ? "ir" : word[^2..];
        return tense != VerbTense.Present && ending != "ar" ? "er-ir" : ending;
    }

    /// <summary>The verb's forms of the tense, or null when they are not all filled in.</summary>
    private static string[]? Forms(Verb verb, VerbTense tense)
    {
        var forms = verb.ConjugationsOf(tense);
        return Verb.IsComplete(forms) ? forms : null;
    }

    private static IReadOnlyList<string>? Regular(Verb verb, VerbTense tense) => VerbFormSuggester.Suggest(verb.BaseValue)?.Of(tense);
}

public enum VerbTense
{
    Present,
    Preterite,
    Imperfect
}
