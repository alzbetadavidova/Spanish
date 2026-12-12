using System.Text.Json;
using Spanish.Core;

namespace Spanish.Tests;

public class AdjectiveLibraryTests
{
    [Test]
    public void Words_IncludeAdjectives()
    {
        var library = TestData.AdjectiveLibrary();

        Assert.That(library.Words.Select(u => u.BaseValue), Is.EqualTo(new[] { "ciudad", "perro", "mujer", "bajo" }));
    }

    [Test]
    public void Adjectives_Null_BecomesEmpty()
    {
        var library = new LearnLibrary { Adjectives = null! };

        Assert.That(library.Adjectives, Is.Empty);
    }

    [Test]
    public void LinkedNounsOf_ReturnsNounsInLinkOrderSkippingUnknown()
    {
        var library = TestData.AdjectiveLibrary();
        var adjective = new Adjective { LinkedNouns = ["Perro", "gato", "mujer"] };

        Assert.That(library.LinkedNounsOf(adjective).Select(n => n.BaseValue), Is.EqualTo(new[] { "perro", "mujer" }));
    }

    [Test]
    public void LinkedNounsOf_NullOrBlankLink_IsSkipped()
    {
        var library = TestData.AdjectiveLibrary();
        var adjective = new Adjective { LinkedNouns = [null!, " ", "mujer"] };

        Assert.Multiple(() =>
        {
            Assert.That(library.LinkedNounsOf(adjective).Select(n => n.BaseValue), Is.EqualTo(new[] { "mujer" }));
            Assert.That(library.CanPractice(new Adjective { Translation = "x", LinkedNouns = [null!, " "] }, ScenarioType.PairWithNoun),
                Is.False);
        });
    }

    [Test]
    public void LinkedNounsOf_Null_Throws()
    {
        Assert.That(() => new LearnLibrary().LinkedNounsOf(null!), Throws.ArgumentNullException);
    }

    [Test]
    public void Validate_UnknownLinkedNoun_IsError()
    {
        var library = TestData.AdjectiveLibrary();
        var candidate = new Adjective { BaseValue = "alto", Translation = "tall", LinkedNouns = ["MUJER", "gato", "casa"] };

        var errors = library.Validate(candidate);

        Assert.That(errors, Is.EqualTo(new[] { new ValidationError(nameof(Adjective.LinkedNouns), "Unknown noun: gato, casa.") }));
    }

    [Test]
    public void Validate_KnownLinkedNouns_IsValid()
    {
        var library = TestData.AdjectiveLibrary();
        var candidate = new Adjective { BaseValue = "alto", Translation = "tall", LinkedNouns = ["Mujer"] };

        Assert.That(library.Validate(candidate), Is.Empty);
    }

    [Test]
    public void Validate_SameWordAsNoun_IsNotDuplicate()
    {
        var library = TestData.AdjectiveLibrary();
        var candidate = new Adjective { BaseValue = "perro", Translation = "dog-like" };

        Assert.That(library.Validate(candidate), Is.Empty);
    }

    [Test]
    public void Validate_DuplicateAdjective_IsError()
    {
        var library = TestData.AdjectiveLibrary();
        var candidate = new Adjective { BaseValue = "BAJO", Translation = "short" };

        Assert.That(library.Validate(candidate),
            Is.EqualTo(new[] { new ValidationError(nameof(LearnUnit.BaseValue), "\"BAJO\" is already in your library.") }));
    }

    [Test]
    public void Validate_BlankOrNullLinks_AreIgnored()
    {
        var library = TestData.AdjectiveLibrary();
        var candidate = new Adjective { BaseValue = "alto", Translation = "tall", LinkedNouns = [" ", null!, "mujer"] };

        Assert.That(library.Validate(candidate), Is.Empty);
    }

    [Test]
    public void Save_NormalizesLinks()
    {
        var library = TestData.AdjectiveLibrary();
        var candidate = new Adjective
        {
            BaseValue = "alto",
            Translation = "tall",
            LinkedNouns = ["MUJER", " ", null!, "mujer", " perro "]
        };

        library.Save(candidate);

        Assert.That(candidate.LinkedNouns, Is.EqualTo(new[] { "mujer", "perro" }));
    }

    [Test]
    public void Save_NounRenamedWhileDuplicateRemains_KeepsLinks()
    {
        var library = TestData.AdjectiveLibrary();
        library.Nouns.Add(TestData.Mujer());
        var edit = TestData.Mujer();
        edit.BaseValue = "señora";

        library.Save(edit, library.Nouns[2]);

        Assert.That(library.Adjectives[0].LinkedNouns, Is.EqualTo(new[] { "mujer", "perro" }));
    }

    [Test]
    public void CanPractice_PairNeedsLinkedNounInLibrary()
    {
        var library = TestData.AdjectiveLibrary();
        var dangling = new Adjective { BaseValue = "alto", Translation = "tall", LinkedNouns = ["gato"] };

        Assert.Multiple(() =>
        {
            Assert.That(library.CanPractice(library.Adjectives[0], ScenarioType.PairWithNoun), Is.True);
            Assert.That(library.CanPractice(dangling, ScenarioType.PairWithNoun), Is.False);
            Assert.That(library.CanPractice(dangling, ScenarioType.Card), Is.True);
            Assert.That(library.CanPractice(library.Nouns[0], ScenarioType.Gender), Is.True);
            Assert.That(library.CanPractice(library.Nouns[0], ScenarioType.PairWithNoun), Is.False);
        });
    }

    [Test]
    public void CanPractice_Null_Throws()
    {
        Assert.That(() => new LearnLibrary().CanPractice(null!, ScenarioType.Card), Throws.ArgumentNullException);
    }

    [Test]
    public void Save_NewAdjective_AddsTrimmed()
    {
        var library = TestData.AdjectiveLibrary();
        var candidate = new Adjective { BaseValue = " alto ", Translation = "tall" };

        library.Save(candidate);

        Assert.Multiple(() =>
        {
            Assert.That(library.Adjectives, Has.Member(candidate));
            Assert.That(candidate.BaseValue, Is.EqualTo("alto"));
        });
    }

    [Test]
    public void Save_ExistingAdjective_CopiesContent()
    {
        var library = TestData.AdjectiveLibrary();
        var bajo = library.Adjectives[0];

        library.Save(new Adjective { BaseValue = "bajo", Translation = "short", LinkedNouns = ["ciudad"] }, bajo);

        Assert.Multiple(() =>
        {
            Assert.That(bajo.Translation, Is.EqualTo("short"));
            Assert.That(bajo.LinkedNouns, Is.EqualTo(new[] { "ciudad" }));
        });
    }

    [Test]
    public void Save_NounRenamed_UpdatesLinks()
    {
        var library = TestData.AdjectiveLibrary();
        library.Adjectives[0].LinkedNouns = ["Mujer", "perro"]; // links match nouns ignoring case
        var mujer = library.Nouns[2];
        var edit = TestData.Mujer();
        edit.BaseValue = " señora ";

        library.Save(edit, mujer);

        Assert.That(library.Adjectives[0].LinkedNouns, Is.EqualTo(new[] { "señora", "perro" }));
    }

    [Test]
    public void Save_NounCaseChanged_FollowsNewSpelling()
    {
        var library = TestData.AdjectiveLibrary();
        var edit = TestData.Mujer();
        edit.BaseValue = "Mujer";

        library.Save(edit, library.Nouns[2]);

        Assert.That(library.Adjectives[0].LinkedNouns, Is.EqualTo(new[] { "Mujer", "perro" }));
    }

    [Test]
    public void Save_NounNameUnchanged_KeepsLinks()
    {
        var library = TestData.AdjectiveLibrary();
        var links = library.Adjectives[0].LinkedNouns;
        var edit = TestData.Mujer();
        edit.Translation = "lady";

        library.Save(edit, library.Nouns[2]);

        Assert.That(library.Adjectives[0].LinkedNouns, Is.SameAs(links));
    }

    [Test]
    public void Remove_Adjective()
    {
        var library = TestData.AdjectiveLibrary();
        var bajo = library.Adjectives[0];

        Assert.Multiple(() =>
        {
            Assert.That(library.Remove(bajo), Is.True);
            Assert.That(library.Adjectives, Is.Empty);
            Assert.That(library.Remove(bajo), Is.False);
        });
    }

    [Test]
    public void Remove_LinkedNoun_RemovesLinks()
    {
        var library = TestData.AdjectiveLibrary();
        library.Adjectives[0].LinkedNouns = ["Mujer", "perro"];

        Assert.Multiple(() =>
        {
            Assert.That(library.Remove(library.Nouns[2]), Is.True);
            Assert.That(library.Adjectives[0].LinkedNouns, Is.EqualTo(new[] { "perro" }));
        });
    }

    [Test]
    public void Remove_DuplicateNoun_KeepsLinksToRemainingNoun()
    {
        var library = TestData.AdjectiveLibrary();
        library.Nouns.Add(TestData.Mujer());

        library.Remove(library.Nouns[2]);

        Assert.That(library.Adjectives[0].LinkedNouns, Is.EqualTo(new[] { "mujer", "perro" }));
    }

    [Test]
    public void Remove_NounNotInLibrary_ReturnsFalseAndKeepsLinks()
    {
        var library = TestData.AdjectiveLibrary();

        Assert.Multiple(() =>
        {
            Assert.That(library.Remove(TestData.Mujer()), Is.False);
            Assert.That(library.Adjectives[0].LinkedNouns, Is.EqualTo(new[] { "mujer", "perro" }));
        });
    }

    [Test]
    public void Deserialize_DropsNullAdjectivesAndNormalizesLinks()
    {
        const string json = """
            {
              "Nouns": [{ "BaseValue": "mujer", "Gender": "Feminine" }],
              "Adjectives": [
                null,
                { "BaseValue": "bajo", "LinkedNouns": ["Mujer", null, "gato", " mujer "], "FeminineValue": null }
              ]
            }
            """;

        var library = JsonSerializer.Deserialize<LearnLibrary>(json, JsonFileStore<LearnLibrary>.Options)!;

        Assert.Multiple(() =>
        {
            Assert.That(library.Adjectives, Has.Count.EqualTo(1));
            Assert.That(library.Adjectives[0].LinkedNouns, Is.EqualTo(new[] { "mujer" }));
            Assert.That(library.Adjectives[0].FeminineValue, Is.Empty);
        });
    }

    [Test]
    public void Serialize_RoundTripsAdjectives()
    {
        var library = TestData.AdjectiveLibrary();
        library.Adjectives[0].MasculinePluralValue = "bajitos";

        var json = JsonSerializer.Serialize(library, JsonFileStore<LearnLibrary>.Options);
        var loaded = JsonSerializer.Deserialize<LearnLibrary>(json, JsonFileStore<LearnLibrary>.Options)!;

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Adjectives[0].BaseValue, Is.EqualTo("bajo"));
            Assert.That(loaded.Adjectives[0].MasculinePluralValue, Is.EqualTo("bajitos"));
            Assert.That(loaded.Adjectives[0].LinkedNouns, Is.EqualTo(new[] { "mujer", "perro" }));
        });
    }

    /// <summary>
    /// Reported from real use: "amable" was marked wrong for "nice". It is a fair translation, and
    /// three of its nearest neighbours already accepted it, so the entry was the odd one out
    /// rather than the checker being strict. Pinned because this is a lexical judgement no rule
    /// can derive - nothing in the data says these four words overlap.
    /// </summary>
    [TestCase("amable")]
    [TestCase("simpático")]
    [TestCase("agradable")]
    [TestCase("bonito")]
    public void SeedLibrary_TheAdjectivesThatMeanNice_AllAcceptIt(string word)
    {
        var adjective = SeedLibrary.Load().Adjectives.Single(a => a.BaseValue == word);

        var result = AnswerChecker.Check("nice", adjective.TranslationAlternatives);

        Assert.That(result.IsCorrect, Is.True,
            $"{word} means nice among other things, so typing \"nice\" has to count");
    }

    /// <summary>
    /// Until this was fixed the bracketed hint was part of the only accepted answer, so "short"
    /// was wrong for corto and the only thing that counted was the literal text "short (length)".
    /// Every one of these entries was unanswerable. Swept rather than pinned, so a new entry with
    /// a hint cannot reintroduce it.
    /// </summary>
    [Test]
    public void SeedLibrary_EveryHintedTranslation_AcceptsThePlainWord()
    {
        var hinted = SeedLibrary.Load().Words
            .Where(w => w.Translation.Contains('('))
            .ToList();

        Assert.That(hinted, Is.Not.Empty, "the sweep is pointless if nothing carries a hint");
        Assert.Multiple(() =>
        {
            foreach (var unit in hinted)
            {
                foreach (var written in unit.Translation.Split(';', StringSplitOptions.TrimEntries))
                {
                    if (!written.Contains('('))
                    {
                        continue;
                    }

                    var plain = written[..written.IndexOf('(')].Trim();
                    if (plain.Length == 0)
                    {
                        continue;
                    }

                    Assert.That(AnswerChecker.Check(plain, unit.TranslationAlternatives).IsCorrect,
                        Is.True, $"{unit.BaseValue}: \"{plain}\" should count for \"{written}\"");
                }
            }
        });
    }

    /// <summary>
    /// The library is written in British English and already accepted the US spelling for some
    /// words but not others, so the same learner was right for one word and wrong for the next.
    /// </summary>
    [TestCase("vecino", "neighbor")]
    [TestCase("barrio", "neighborhood")]
    [TestCase("teatro", "theater")]
    [TestCase("metro", "meter")]
    [TestCase("hacha", "ax")]
    [TestCase("centro", "center")]
    [TestCase("gris", "gray")]
    [TestCase("favorito", "favorite")]
    public void SeedLibrary_USSpelling_Counts(string word, string typed)
    {
        var unit = SeedLibrary.Load().Words.Single(w => w.BaseValue == word);

        Assert.That(AnswerChecker.Check(typed, unit.TranslationAlternatives).IsCorrect, Is.True);
    }

    /// <summary>
    /// Normalize collapses spaces but leaves hyphens alone, so "hardworking" missed "hard-working"
    /// by a character.
    /// </summary>
    [TestCase("trabajador", "hardworking")]
    [TestCase("pelirrojo", "redheaded")]
    public void SeedLibrary_WordsWrittenWithAHyphen_AlsoCountWithout(string word, string typed)
    {
        var unit = SeedLibrary.Load().Words.Last(w => w.BaseValue == word);

        Assert.That(AnswerChecker.Check(typed, unit.TranslationAlternatives).IsCorrect, Is.True);
    }

    [TestCase("tímido", "timid")]
    [TestCase("antipático", "unpleasant")]
    [TestCase("avión", "airplane")]
    [TestCase("moto", "motorcycle")]
    [TestCase("piscina", "pool")]
    [TestCase("examen", "test")]
    [TestCase("parecer", "to appear")]
    [TestCase("cerrar", "to shut")]
    [TestCase("piedra", "rock")]
    [TestCase("pueblo", "town")]
    public void SeedLibrary_TheOtherEverydayTranslation_Counts(string word, string typed)
    {
        var unit = SeedLibrary.Load().Words.Single(w => w.BaseValue == word);

        Assert.That(AnswerChecker.Check(typed, unit.TranslationAlternatives).IsCorrect, Is.True);
    }

    /// <summary>Widening what counts must not make everything count.</summary>
    [TestCase("corto", "tall")]
    [TestCase("vecino", "nightingale")]
    [TestCase("tímido", "loud")]
    public void SeedLibrary_AWrongAnswer_IsStillWrong(string word, string typed)
    {
        var unit = SeedLibrary.Load().Words.Single(w => w.BaseValue == word);

        Assert.That(AnswerChecker.Check(typed, unit.TranslationAlternatives).IsCorrect, Is.False);
    }

    [Test]
    public void SeedLibrary_AdjectivesAreValidAndPracticable()
    {
        var library = SeedLibrary.Load();

        Assert.That(library.Adjectives, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            foreach (var adjective in library.Adjectives)
            {
                Assert.That(library.Validate(adjective, adjective), Is.Empty, adjective.BaseValue);
                Assert.That(library.CanPractice(adjective, ScenarioType.PairWithNoun), Is.True, adjective.BaseValue);
            }
        });
    }

    [Test]
    public void SeedLibrary_NounsAndVerbsAreValidAndPracticable()
    {
        var library = SeedLibrary.Load();

        Assert.Multiple(() =>
        {
            foreach (var unit in library.Nouns.Cast<LearnUnit>().Concat(library.Verbs))
            {
                Assert.That(library.Validate(unit, unit), Is.Empty, unit.BaseValue);
                // Nouns without a common plural (e.g. salud) leave it empty and skip the plural scenario.
                var scenarios = unit.SupportedScenarios.Where(t => t != ScenarioType.Plural || unit is Noun { PluralValue.Length: > 0 });
                Assert.That(scenarios.All(t => library.CanPractice(unit, t)), Is.True, unit.BaseValue);
            }
        });
    }

    /// <summary>Seed nouns the stressed-a guess gets wrong, e.g. la hache.</summary>
    private static readonly string[] StressedAExceptions = [];

    [Test]
    public void SeedLibrary_FeminineNounsWithStressedA_TakeEl()
    {
        var nouns = SeedLibrary.Load().Nouns;
        var feminine = nouns.Where(n => n.Gender == Gender.Feminine && !StressedAExceptions.Contains(n.BaseValue)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(nouns.Where(n => n.TakesElInSingular), Has.All.Matches<Noun>(n => n.Gender == Gender.Feminine));
            Assert.That(feminine, Has.Some.Matches<Noun>(n => n.BaseValue == "agua" && n.TakesElInSingular));
            foreach (var noun in feminine)
            {
                Assert.That(noun.TakesElInSingular, Is.EqualTo(StressedASuggester.StartsWithStressedA(noun.BaseValue)), noun.BaseValue);
            }
        });
    }
}
