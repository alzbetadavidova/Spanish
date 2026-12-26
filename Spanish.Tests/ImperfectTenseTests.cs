using System.Text.Json;
using Spanish.Core;

namespace Spanish.Tests;

/// <summary>The imperfect, from its regular forms to the exercises, notes and rules built on them.</summary>
public class ImperfectTenseTests
{
    private static readonly string[] Era = ["era", "eras", "era", "éramos", "eran"];
    private static readonly string[] Iba = ["iba", "ibas", "iba", "íbamos", "iban"];
    private static readonly string[] Veia = ["veía", "veías", "veía", "veíamos", "veían"];

    private readonly FakeClock _clock = new();

    /// <summary>A verb with only its imperfect filled in.</summary>
    private static Verb WithImperfect(string infinitive, params string[] imperfect) => new()
    {
        BaseValue = infinitive,
        Translation = "x",
        ImperfectConjugations = imperfect
    };

    /// <summary>A verb whose imperfect is the one the rules give.</summary>
    private static Verb Regular(string infinitive) =>
        WithImperfect(infinitive, [..VerbFormSuggester.Suggest(infinitive)!.Imperfect]);

    // --- Regular forms ---

    [TestCase("hablar", "hablaba hablabas hablaba hablábamos hablaban")]
    [TestCase("comer", "comía comías comía comíamos comían")]
    [TestCase("vivir", "vivía vivías vivía vivíamos vivían")]
    [TestCase("oír", "oía oías oía oíamos oían")]
    [TestCase("  Buscar ", "buscaba buscabas buscaba buscábamos buscaban")]
    public void Suggest_Imperfect_FollowsTheRules(string infinitive, string expected)
    {
        Assert.That(VerbFormSuggester.Suggest(infinitive)!.Imperfect, Is.EqualTo(expected.Split(' ')));
    }

    [Test]
    public void VerbFormsOf_GivesEachTense()
    {
        var forms = VerbFormSuggester.Suggest("hablar")!;

        Assert.Multiple(() =>
        {
            Assert.That(forms.Of(VerbTense.Present), Is.SameAs(forms.Present));
            Assert.That(forms.Of(VerbTense.Preterite), Is.SameAs(forms.Preterite));
            Assert.That(forms.Of(VerbTense.Imperfect), Is.SameAs(forms.Imperfect));
        });
    }

    // --- The verb ---

    [Test]
    public void Verb_ConjugationsOf_GivesEachTensesStoredForms()
    {
        var hablar = TestData.Hablar();

        Assert.Multiple(() =>
        {
            Assert.That(hablar.ConjugationsOf(VerbTense.Present), Is.SameAs(hablar.PresentConjugations));
            Assert.That(hablar.ConjugationsOf(VerbTense.Preterite), Is.SameAs(hablar.PreteriteConjugations));
            Assert.That(hablar.ConjugationsOf(VerbTense.Imperfect), Is.SameAs(hablar.ImperfectConjugations));
        });
    }

    [Test]
    public void Verb_NullImperfect_BecomesEmpty()
    {
        var verb = new Verb { ImperfectConjugations = null! };

        Assert.That(verb.ImperfectConjugations, Is.EqualTo(Verb.EmptyConjugations()));
    }

    [TestCase(ScenarioType.Imperfect)]
    [TestCase(ScenarioType.ImperfectEndings)]
    public void Verb_CanPracticeTheImperfect_OnlyWithAllItsForms(ScenarioType type)
    {
        var incomplete = TestData.Hablar();
        incomplete.ImperfectConjugations = ["hablaba", "", "hablaba", "hablábamos", "hablaban"];

        Assert.Multiple(() =>
        {
            Assert.That(TestData.Hablar().CanPractice(type), Is.True);
            Assert.That(incomplete.CanPractice(type), Is.False);
        });
    }

    [Test]
    public void Verb_CopyContentFrom_CopiesTheImperfect()
    {
        var copy = new Verb();
        var hablar = TestData.Hablar();

        copy.CopyContentFrom(hablar);

        Assert.Multiple(() =>
        {
            Assert.That(copy.ImperfectConjugations, Is.EqualTo(hablar.ImperfectConjugations));
            Assert.That(copy.ImperfectConjugations, Is.Not.SameAs(hablar.ImperfectConjugations));
        });
    }

    /// <summary>pedir with an imperfect entered wrongly in él and ellos, as a hand-edited file might hold it.</summary>
    private static Verb PartlyIrregular() =>
        WithImperfect("pedir", "pedía", "pedías", "pidía", "pedíamos", "pidían");

    [Test]
    public void Verb_PartsOf_ImperfectBrokenInEveryPersonOrNone_IsWhole()
    {
        // ser, ir and ver break the rule in every person, so there is no regular part to tell apart.
        Assert.Multiple(() =>
        {
            Assert.That(TestData.Hablar().PartsOf(ScenarioType.Imperfect), Is.EqualTo(new[] { ConjugationPart.All }));
            Assert.That(WithImperfect("ser", Era).PartsOf(ScenarioType.Imperfect), Is.EqualTo(new[] { ConjugationPart.All }));
        });
    }

    [Test]
    public void Verb_PartsOf_ImperfectBrokenInSomePersons_IsSplitLikeTheOtherTenses()
    {
        Assert.Multiple(() =>
        {
            Assert.That(PartlyIrregular().PartsOf(ScenarioType.Imperfect),
                Is.EqualTo(new[] { ConjugationPart.Regular, ConjugationPart.Irregular }));
            // The endings drill asks every person at once, so it is never split.
            Assert.That(PartlyIrregular().PartsOf(ScenarioType.ImperfectEndings), Is.EqualTo(new[] { ConjugationPart.All }));
        });
    }

    [Test]
    public void VerbTenseSwitches_UnknownTense_Throw()
    {
        const VerbTense unknown = (VerbTense)99;

        Assert.Multiple(() =>
        {
            Assert.That(() => VerbFormSuggester.Suggest("hablar")!.Of(unknown), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => TestData.Hablar().ConjugationsOf(unknown), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => Irregularities.KindOf(unknown), Throws.TypeOf<ArgumentOutOfRangeException>());
        });
    }

    [TestCase(VerbTense.Present, IrregularityKind.IrregularPresent)]
    [TestCase(VerbTense.Preterite, IrregularityKind.IrregularPreterite)]
    [TestCase(VerbTense.Imperfect, IrregularityKind.IrregularImperfect)]
    public void KindOf_EachTense(VerbTense tense, IrregularityKind expected)
    {
        Assert.That(Irregularities.KindOf(tense), Is.EqualTo(expected));
    }

    // --- Families and rules ---

    [TestCase(ScenarioType.Imperfect)]
    [TestCase(ScenarioType.ImperfectEndings)]
    public void TenseOf_TheImperfectScenarios(ScenarioType type)
    {
        Assert.That(VerbFamilies.TenseOf(type), Is.EqualTo(VerbTense.Imperfect));
    }

    [TestCase("hablar", ScenarioType.Imperfect, "Imperfect:ar")]
    [TestCase("hablar", ScenarioType.ImperfectEndings, "ImperfectEndings:ar")]
    [TestCase("comer", ScenarioType.Imperfect, "Imperfect:er-ir")]
    [TestCase("vivir", ScenarioType.Imperfect, "Imperfect:er-ir")]
    [TestCase("oír", ScenarioType.ImperfectEndings, "ImperfectEndings:er-ir")]
    public void RuleOf_RegularImperfect_ErAndIrShareTheRule(string infinitive, ScenarioType type, string expected)
    {
        Assert.That(VerbFamilies.RuleOf(Regular(infinitive), type, ConjugationPart.All), Is.EqualTo(expected));
    }

    private static IEnumerable<TestCaseData> IrregularImperfects()
    {
        yield return new TestCaseData("ser", Era).SetArgDisplayNames("ser");
        yield return new TestCaseData("ir", Iba).SetArgDisplayNames("ir");
        yield return new TestCaseData("ver", Veia).SetArgDisplayNames("ver");
    }

    [TestCaseSource(nameof(IrregularImperfects))]
    public void IrregularImperfect_IsOneOfAKind(string infinitive, string[] imperfect)
    {
        var verb = WithImperfect(infinitive, imperfect);

        Assert.Multiple(() =>
        {
            Assert.That(VerbFamilies.IrregularPersons(verb, VerbTense.Imperfect), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
            Assert.That(VerbFamilies.Of(verb, VerbTense.Imperfect), Is.Null);
            Assert.That(VerbFamilies.RuleOf(verb, ScenarioType.Imperfect, ConjugationPart.All), Is.Null);
        });
    }

    [Test]
    public void Of_RegularImperfect_IsNull()
    {
        Assert.That(VerbFamilies.Of(TestData.Hablar(), VerbTense.Imperfect), Is.Null);
    }

    [TestCase("tener", "tuve tuviste tuvo tuvimos tuvieron")] // reads as the strong preterite
    [TestCase("pedir", "pedía pedías pidía pedíamos pidían")] // reads as a stem change in él and ellos
    public void Of_ImperfectThatLooksLikeAFamily_IsStillNull(string infinitive, string forms)
    {
        // The imperfect has no families, so a form entered wrongly must not borrow a preterite family's note.
        var verb = WithImperfect(infinitive, forms.Split(' '));

        Assert.Multiple(() =>
        {
            Assert.That(VerbFamilies.Of(verb, VerbTense.Imperfect), Is.Null);
            Assert.That(Factory(verb).Create(verb, ScenarioType.ImperfectEndings, Direction.Mixed).Notes.Select(n => n.Kind),
                Is.Not.Empty.And.All.EqualTo(IrregularityKind.IrregularImperfect));
        });
    }

    [Test]
    public void KnownRules_SolidRegularImperfects_KnowTheImperfectRule()
    {
        var verbs = new[] { "hablar", "mirar", "tomar" }.Select(Regular).ToList();
        foreach (var verb in verbs)
        {
            for (var i = 0; i < LearnSession.KnownRuleStrength; i++)
            {
                verb.RecordAnswer(ScenarioType.Imperfect, true, _clock.Now);
            }
        }

        Assert.That(LearnSession.KnownRules(verbs), Is.EquivalentTo(new[] { "Imperfect:ar" }));
    }

    // --- Irregularity notes ---

    [Test]
    public void Irregularities_IrregularImperfect_ListsEveryPerson()
    {
        var ser = WithImperfect("ser", Era);

        Assert.That(Irregularities.Of(ser), Is.EqualTo(new[]
        {
            new Irregularity(IrregularityKind.IrregularImperfect,
                "Irregular imperfect: yo era · tú eras · él era · nosotros éramos · ellos eran.")
        }));
    }

    [Test]
    public void Irregularities_RegularImperfect_HasNoNote()
    {
        Assert.That(Irregularities.Of(TestData.Hablar()), Is.Empty);
    }

    [TestCase(ScenarioType.Imperfect, true)]
    [TestCase(ScenarioType.ImperfectEndings, true)]
    [TestCase(ScenarioType.Present, false)]
    [TestCase(ScenarioType.Preterite, false)]
    [TestCase(ScenarioType.Card, true)]
    public void Irregularities_For_TheImperfectNoteBelongsToTheImperfect(ScenarioType type, bool shown)
    {
        var ser = WithImperfect("ser", Era);

        Assert.That(Irregularities.For(ser, type).Any(i => i.Kind == IrregularityKind.IrregularImperfect), Is.EqualTo(shown));
    }

    // --- Exercises ---

    private static ScenarioFactory Factory(params Verb[] verbs) => new(new FakeRandom(), new LearnLibrary { Verbs = [..verbs] });

    [Test]
    public void Create_Imperfect_AsksOneForm()
    {
        var hablar = TestData.Hablar();

        var scenario = (TypedScenario)Factory(hablar).Create(hablar, ScenarioType.Imperfect, Direction.Mixed);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Type, Is.EqualTo(ScenarioType.Imperfect));
            Assert.That(scenario.Instruction, Is.EqualTo(ScenarioFactory.ImperfectInstruction));
            Assert.That(scenario.Prompt, Is.EqualTo("hablar"));
            Assert.That(scenario.PromptDetail, Is.EqualTo("yo"));
            Assert.That(scenario.ExpectedAnswers, Is.EqualTo(new[] { "hablaba", "Yo hablaba" }));
            Assert.That(scenario.Notes, Is.Empty);
        });
    }

    [Test]
    public void Create_ImperfectIrregularPart_AsksOnlyAPersonThatBreaksTheRule()
    {
        var pedir = PartlyIrregular();

        var scenario = (TypedScenario)Factory(pedir).Create(pedir, ScenarioType.Imperfect, Direction.Mixed, ConjugationPart.Irregular);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Part, Is.EqualTo(ConjugationPart.Irregular));
            Assert.That(scenario.ExpectedAnswers[0], Is.EqualTo("pidía"));
        });
    }

    [Test]
    public void Create_ImperfectEndings_SplitsEveryFormAfterTheRoot()
    {
        var hablar = TestData.Hablar();

        var scenario = (EndingsScenario)Factory(hablar).Create(hablar, ScenarioType.ImperfectEndings, Direction.Mixed);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Instruction, Is.EqualTo("Fill in the endings · imperfect"));
            Assert.That(scenario.Rows.Select(r => r.Root), Is.All.EqualTo("habl"));
            Assert.That(scenario.Rows.Select(r => r.Ending), Is.EqualTo(new[] { "aba", "abas", "aba", "ábamos", "aban" }));
        });
    }

    [Test]
    public void Create_ImperfectOfSer_TypesEveryFormWholeAndExplainsWhy()
    {
        var ser = WithImperfect("ser", Era);

        var scenario = (EndingsScenario)Factory(ser).Create(ser, ScenarioType.ImperfectEndings, Direction.Mixed);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Rows.Select(r => r.HasRoot), Is.All.False);
            Assert.That(scenario.Notes.Select(n => n.Kind), Is.EqualTo(new[] { IrregularityKind.IrregularImperfect }));
        });
    }

    [Test]
    public void Create_ImperfectEndingsOfAWordThatIsNoInfinitive_TypesEveryFormWhole()
    {
        // A hand-entered "verb" without -ar, -er or -ir has no root and no rule to split by.
        var verb = WithImperfect("hablarse", "me hablaba", "te hablabas", "se hablaba", "nos hablábamos", "se hablaban");

        var scenario = (EndingsScenario)Factory(verb).Create(verb, ScenarioType.ImperfectEndings, Direction.Mixed);

        Assert.That(scenario.Rows.Select(r => r.HasRoot), Is.All.False);
    }

    [Test]
    public void Create_ImperfectWithoutForms_Throws()
    {
        var verb = TestData.Tener();

        Assert.That(() => Factory(verb).Create(verb, ScenarioType.Imperfect, Direction.Mixed), Throws.ArgumentException);
    }

    // --- Library ---

    [Test]
    public void OnDeserialized_NullImperfectForms_BecomeEmpty()
    {
        const string json = """{"Verbs":[{"BaseValue":"hablar","ImperfectConjugations":["hablaba",null,"hablaba","hablábamos","hablaban"]}]}""";

        var library = JsonSerializer.Deserialize<LearnLibrary>(json, JsonFileStore<LearnLibrary>.Options)!;

        Assert.That(library.Verbs[0].ImperfectConjugations[1], Is.Empty);
    }

    [Test]
    public void Validate_PartlyFilledImperfect_IsAnError()
    {
        var verb = TestData.Hablar();
        verb.BaseValue = "mirar";
        verb.Topics = [];
        verb.ImperfectConjugations = ["miraba", "", "", "", ""];

        var errors = new LearnLibrary().Validate(verb);

        Assert.That(errors, Is.EqualTo(new[]
        {
            new ValidationError(nameof(Verb.ImperfectConjugations), "Fill in all 5 imperfect forms or leave them all empty.")
        }));
    }

    [Test]
    public void Validate_EmptyImperfect_IsFine()
    {
        var verb = TestData.Hablar();
        verb.Topics = [];
        verb.ImperfectConjugations = Verb.EmptyConjugations();

        Assert.That(new LearnLibrary().Validate(verb), Is.Empty);
    }

    [Test]
    public void Deserialize_ALibraryWrittenBeforeTheImperfect_IsOutOfDate()
    {
        const string json = """{"TranslationsVersion":1,"Verbs":[]}""";

        var library = JsonSerializer.Deserialize<LearnLibrary>(json, JsonFileStore<LearnLibrary>.Options)!;

        Assert.Multiple(() =>
        {
            Assert.That(library.FormsVersion, Is.Zero);
            Assert.That(library.NeedsUpgrade, Is.True);
        });
    }

    [TestCase(0, 0, true)]
    [TestCase(LearnLibrary.CurrentTranslationsVersion, 0, true)]
    [TestCase(0, LearnLibrary.CurrentFormsVersion, true)]
    [TestCase(LearnLibrary.CurrentTranslationsVersion, LearnLibrary.CurrentFormsVersion, false)]
    public void NeedsUpgrade_WhenEitherPartIsBehind(int translations, int forms, bool expected)
    {
        var library = new LearnLibrary { TranslationsVersion = translations, FormsVersion = forms };

        Assert.That(library.NeedsUpgrade, Is.EqualTo(expected));
    }

    /// <summary>A starter with hablar's added translation and ser's imperfect, and a library missing both.</summary>
    private static (LearnLibrary Library, LearnLibrary Starter) Behind(int translations, int forms)
    {
        var starter = new LearnLibrary
        {
            Verbs = [new Verb { BaseValue = "hablar", Translation = "to speak; to talk" }, WithImperfect("ser", Era)]
        };
        var library = new LearnLibrary
        {
            TranslationsVersion = translations,
            FormsVersion = forms,
            Verbs = [new Verb { BaseValue = "hablar", Translation = "to speak" }, new Verb { BaseValue = "ser", Translation = "to be" }]
        };
        return (library, starter);
    }

    [TestCase(0, 0, true, true)]
    [TestCase(0, LearnLibrary.CurrentFormsVersion, true, false)]
    [TestCase(LearnLibrary.CurrentTranslationsVersion, 0, false, true)]
    [TestCase(LearnLibrary.CurrentTranslationsVersion, LearnLibrary.CurrentFormsVersion, false, false)]
    public void UpgradeFrom_TakesOverOnlyWhatIsBehind(int translations, int forms, bool translationsAdded, bool formsAdded)
    {
        var (library, starter) = Behind(translations, forms);

        library.UpgradeFrom(starter);

        Assert.Multiple(() =>
        {
            Assert.That(library.Verbs[0].Translation, Is.EqualTo(translationsAdded ? "to speak; to talk" : "to speak"));
            Assert.That(Verb.IsComplete(library.Verbs[1].ImperfectConjugations), Is.EqualTo(formsAdded));
            Assert.That(library.NeedsUpgrade, Is.False);
        });
    }

    [Test]
    public void UpgradeFromAndAddMissingImperfect_NullStarter_Throw()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => new LearnLibrary().UpgradeFrom(null!), Throws.ArgumentNullException);
            Assert.That(() => new LearnLibrary().AddMissingImperfect(null!), Throws.ArgumentNullException);
        });
    }

    private static readonly string[] Bailaba = ["bailaba", "bailabas", "bailaba", "bailábamos", "bailaban"];

    /// <summary>A starter with ser, the least a real starter has.</summary>
    private static LearnLibrary Starter() => new() { Verbs = [WithImperfect("ser", Era)] };

    [Test]
    public void AddMissingImperfect_StarterVerb_TakesTheStartersForms()
    {
        var library = new LearnLibrary { Verbs = [new Verb { BaseValue = " Ser ", Translation = "to be" }] };
        var starter = new LearnLibrary { Verbs = [WithImperfect("ser", Era)] };

        library.AddMissingImperfect(starter);

        Assert.Multiple(() =>
        {
            Assert.That(library.Verbs[0].ImperfectConjugations, Is.EqualTo(Era));
            Assert.That(library.Verbs[0].ImperfectConjugations, Is.Not.SameAs(starter.Verbs[0].ImperfectConjugations));
            Assert.That(library.FormsVersion, Is.EqualTo(LearnLibrary.CurrentFormsVersion));
        });
    }

    [Test]
    public void AddMissingImperfect_OwnVerb_TakesTheRegularForms()
    {
        var library = new LearnLibrary { Verbs = [new Verb { BaseValue = "bailar", Translation = "to dance" }] };

        library.AddMissingImperfect(Starter());

        Assert.That(library.Verbs[0].ImperfectConjugations,
            Is.EqualTo(new[] { "bailaba", "bailabas", "bailaba", "bailábamos", "bailaban" }));
    }

    [Test]
    public void AddMissingImperfect_StarterVerbWithoutAnImperfect_TakesTheRegularForms()
    {
        var library = new LearnLibrary { Verbs = [new Verb { BaseValue = "comer" }] };
        var starter = new LearnLibrary { Verbs = [new Verb { BaseValue = "comer" }] };

        library.AddMissingImperfect(starter);

        Assert.That(library.Verbs[0].ImperfectConjugations, Is.EqualTo(new[] { "comía", "comías", "comía", "comíamos", "comían" }));
    }

    [Test]
    public void AddMissingImperfect_WhitespaceOnlyImperfect_TakesTheRegularForms()
    {
        var library = new LearnLibrary { Verbs = [WithImperfect("bailar", " ", "", "", "", "")] };

        library.AddMissingImperfect(Starter());

        Assert.That(library.Verbs[0].ImperfectConjugations, Is.EqualTo(Bailaba));
    }

    [TestCase("ir a comer")]
    [TestCase("dejar de fumar")]
    [TestCase("ser/estar")]
    [TestCase("ir\u00a0a comer")]
    public void AddMissingImperfect_Phrase_StaysEmpty(string phrase)
    {
        // The rules would conjugate the phrase's last letters: "ir a comía".
        var library = new LearnLibrary { Verbs = [new Verb { BaseValue = phrase }] };

        library.AddMissingImperfect(Starter());

        Assert.That(library.Verbs[0].ImperfectConjugations, Is.EqualTo(Verb.EmptyConjugations()));
    }

    [TestCase("prever")]
    [TestCase("entrever")]
    [TestCase("rever")]
    [TestCase("antever")]
    public void AddMissingImperfect_CompoundOfVer_StaysEmpty(string compound)
    {
        // They keep ver's e (preveía), which the rules would drop (prevía).
        var library = new LearnLibrary { Verbs = [new Verb { BaseValue = compound }] };

        library.AddMissingImperfect(Starter());

        Assert.That(library.Verbs[0].ImperfectConjugations, Is.EqualTo(Verb.EmptyConjugations()));
    }

    [Test]
    public void AddMissingImperfect_StarterWithoutVerbs_ChangesNothingAndStaysOutOfDate()
    {
        var library = new LearnLibrary { Verbs = [new Verb { BaseValue = "ser" }] };

        library.AddMissingImperfect(new LearnLibrary());

        Assert.Multiple(() =>
        {
            Assert.That(library.Verbs[0].ImperfectConjugations, Is.EqualTo(Verb.EmptyConjugations()));
            Assert.That(library.FormsVersion, Is.Zero);
        });
    }

    [Test]
    public async Task StarterUpgrade_ALibraryFileFromBeforeTheImperfect_IsFilledInWhenLoaded()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"spanish-imperfect-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var file = Path.Combine(directory, "library.json");
            await File.WriteAllTextAsync(file, $$"""
                {"TranslationsVersion":{{LearnLibrary.CurrentTranslationsVersion}},
                 "Verbs":[{"BaseValue":"ser","Translation":"to be"},{"BaseValue":"bailar","Translation":"to dance"}]}
                """);
            var store = new JsonFileStore<LearnLibrary>(file, () => File.OpenRead(SeedLibrary.Path), () => new LearnLibrary(),
                _clock, LearnLibrary.StarterUpgrade);

            var library = (await store.LoadAsync()).Value;

            Assert.Multiple(() =>
            {
                Assert.That(library.Verbs[0].ImperfectConjugations, Is.EqualTo(Era));
                Assert.That(library.Verbs[1].ImperfectConjugations, Is.EqualTo(Bailaba));
                Assert.That(library.FormsVersion, Is.EqualTo(LearnLibrary.CurrentFormsVersion));
            });
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public void AddMissingImperfect_NoInfinitive_StaysEmpty()
    {
        var library = new LearnLibrary { Verbs = [new Verb { BaseValue = "llamarse" }] };

        library.AddMissingImperfect(Starter());

        Assert.That(library.Verbs[0].ImperfectConjugations, Is.EqualTo(Verb.EmptyConjugations()));
    }

    [Test]
    public void AddMissingImperfect_AnImperfectTheUserStarted_IsLeftAlone()
    {
        string[] started = ["hablaba", "", "", "", ""];
        var library = new LearnLibrary { Verbs = [WithImperfect("hablar", started)] };

        library.AddMissingImperfect(Starter());

        Assert.That(library.Verbs[0].ImperfectConjugations, Is.EqualTo(started));
    }

    [Test]
    public void SeedLibrary_EveryVerbHasAnImperfect_RegularButForSerIrAndVer()
    {
        var seed = SeedLibrary.Load();
        var irregular = seed.Verbs.Where(v => VerbFamilies.IrregularPersons(v, VerbTense.Imperfect).Count > 0)
            .Select(v => v.BaseValue);

        Assert.Multiple(() =>
        {
            Assert.That(seed.Verbs, Has.Count.EqualTo(70));
            Assert.That(seed.FormsVersion, Is.EqualTo(LearnLibrary.CurrentFormsVersion));
            Assert.That(seed.NeedsUpgrade, Is.False);
            Assert.That(seed.Verbs.Where(v => !v.CanPractice(ScenarioType.Imperfect)).Select(v => v.BaseValue), Is.Empty);
            Assert.That(irregular, Is.EquivalentTo(new[] { "ser", "ir", "ver" }));
            Assert.That(seed.Verbs.Single(v => v.BaseValue == "ir").ImperfectConjugations, Is.EqualTo(Iba));
            Assert.That(seed.Verbs.Single(v => v.BaseValue == "ver").ImperfectConjugations, Is.EqualTo(Veia));
            Assert.That(seed.Verbs.Single(v => v.BaseValue == "ser").ImperfectConjugations, Is.EqualTo(Era));
        });
    }

    // --- Settings ---

    [Test]
    public void DefaultSettings_PracticeTheImperfect()
    {
        Assert.That(new SessionSettings().VerbScenarioTypes,
            Does.Contain(ScenarioType.Imperfect).And.Contain(ScenarioType.ImperfectEndings));
    }

    [Test]
    public void Upgraded_UpToDate_IsTheSameInstance()
    {
        var settings = new SessionSettings
        {
            VerbScenarioTypes = [ScenarioType.Present],
            ScenariosVersion = SessionSettings.CurrentScenariosVersion
        };

        Assert.That(settings.Upgraded(), Is.SameAs(settings));
    }

    [TestCase(new[] { ScenarioType.Card, ScenarioType.Present, ScenarioType.PresentEndings },
        new[] { ScenarioType.Card, ScenarioType.Present, ScenarioType.PresentEndings, ScenarioType.Imperfect, ScenarioType.ImperfectEndings })]
    [TestCase(new[] { ScenarioType.Preterite }, new[] { ScenarioType.Preterite, ScenarioType.Imperfect })]
    [TestCase(new[] { ScenarioType.PreteriteEndings }, new[] { ScenarioType.PreteriteEndings, ScenarioType.ImperfectEndings })]
    [TestCase(new[] { ScenarioType.Present, ScenarioType.Imperfect }, new[] { ScenarioType.Present, ScenarioType.Imperfect })]
    [TestCase(new[] { ScenarioType.Card, ScenarioType.Gerund }, new[] { ScenarioType.Card, ScenarioType.Gerund })]
    public void Upgraded_AddsEachNewScenarioOnlyWhereItsSkillIsPracticed(ScenarioType[] saved, ScenarioType[] expected)
    {
        // Someone who turned off every endings drill, or every tense, said they don't want one.
        var upgraded = new SessionSettings { VerbScenarioTypes = saved }.Upgraded();

        Assert.Multiple(() =>
        {
            Assert.That(upgraded.VerbScenarioTypes, Is.EqualTo(expected));
            Assert.That(upgraded.ScenariosVersion, Is.EqualTo(SessionSettings.CurrentScenariosVersion));
            Assert.That(upgraded.Upgraded(), Is.SameAs(upgraded));
        });
    }

    [Test]
    public void Deserialize_ASettingsFileWrittenBeforeTheImperfect_GetsIt()
    {
        // What every settings.json already on disk looks like: its own verb list and no version. The app and the
        // phone's reminder both read it, so the upgrade happens as it is read.
        const string json = """{"VerbScenarioTypes":["Card","Fill","Present","Preterite"]}""";

        var settings = JsonSerializer.Deserialize<SessionSettings>(json, JsonFileStore<SessionSettings>.Options)!;

        Assert.Multiple(() =>
        {
            Assert.That(settings.VerbScenarioTypes, Is.EqualTo(new[]
            {
                ScenarioType.Card, ScenarioType.Fill, ScenarioType.Present, ScenarioType.Preterite, ScenarioType.Imperfect
            }));
            Assert.That(settings.ScenariosVersion, Is.EqualTo(SessionSettings.CurrentScenariosVersion));
        });
    }

    [Test]
    public void Deserialize_SettingsSavedAfterTheImperfectWithoutIt_StayWithoutIt()
    {
        var saved = new SessionSettings
        {
            VerbScenarioTypes = [ScenarioType.Present],
            ScenariosVersion = SessionSettings.CurrentScenariosVersion
        };

        var json = JsonSerializer.Serialize(saved, JsonFileStore<SessionSettings>.Options);
        var read = JsonSerializer.Deserialize<SessionSettings>(json, JsonFileStore<SessionSettings>.Options)!;

        Assert.That(read.VerbScenarioTypes, Is.EqualTo(new[] { ScenarioType.Present }));
    }

    [Test]
    public void Session_AKnownWordsNewImperfect_ComesWhenNothingIsDue()
    {
        // hablar was met by its card: the imperfect costs no new word, so even a day with no room for new words asks it.
        var hablar = TestData.Hablar();
        hablar.RecordAnswer(ScenarioType.Card, true, _clock.Now);
        var library = new LearnLibrary { Verbs = [hablar] };
        var settings = new SessionSettings
        {
            IncludeNumerals = false,
            VerbScenarioTypes = [ScenarioType.Card, ScenarioType.Imperfect],
            NewWordsPerDay = 0
        };
        var random = new FakeRandom();

        var next = new LearnSession(library, settings, new ScenarioFactory(random, library), random, _clock).Next();

        Assert.That(next!.Type, Is.EqualTo(ScenarioType.Imperfect));
    }

    [Test]
    public void Session_DefaultSettings_AskTheImperfect()
    {
        var library = new LearnLibrary { Verbs = [TestData.Hablar()] };

        var types = LearnSession.GetExercises(library, new SessionSettings()).Select(e => e.Type);

        Assert.That(types, Does.Contain(ScenarioType.Imperfect).And.Contain(ScenarioType.ImperfectEndings));
    }
}
