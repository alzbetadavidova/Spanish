using System.Text.Json;
using Spanish.Core;

namespace Spanish.Tests;

/// <summary>A tense practiced in parts (puedo apart from podemos), and rules that, once known, are asked less.</summary>
public class ConjugationPartTests
{
    private readonly FakeClock _clock = new();

    private static readonly SessionSettings PreteriteOnly = new()
    {
        IncludeNouns = false,
        IncludeAdjectives = false,
        IncludePrepositions = false,
        IncludeNumerals = false,
        VerbScenarioTypes = [ScenarioType.Preterite]
    };

    private static readonly SessionSettings PresentOnly = PreteriteOnly with { VerbScenarioTypes = [ScenarioType.Present] };

    private static Verb Ar(string infinitive)
    {
        var stem = infinitive[..^2];
        return VerbFamiliesTests.Verb(infinitive,
            $"{stem}o {stem}as {stem}a {stem}amos {stem}an",
            $"{stem}é {stem}aste {stem}ó {stem}amos {stem}aron");
    }

    private static Verb Poder() => VerbFamiliesTests.Verb("poder", "puedo puedes puede podemos pueden",
        "pude pudiste pudo pudimos pudieron");

    private static Verb Volver() => VerbFamiliesTests.Verb("volver", "vuelvo vuelves vuelve volvemos vuelven",
        "volví volviste volvió volvimos volvieron");

    private LearnSession CreateSession(LearnLibrary library, SessionSettings settings, FakeRandom? random = null)
    {
        random ??= new FakeRandom();
        return new LearnSession(library, settings, new ScenarioFactory(random, library), random, _clock);
    }

    /// <summary>Answers the tense right <paramref name="times"/> times, the last of them <paramref name="daysAgo"/> days ago.</summary>
    private Verb Answered(Verb verb, ScenarioType type, int times, int daysAgo, bool lastRight = true)
    {
        for (var i = 0; i < times; i++)
        {
            verb.RecordAnswer(type, i < times - 1 || lastRight, _clock.Now.AddDays(-daysAgo));
        }

        return verb;
    }

    // --- Parts ---

    [Test]
    public void PartsOf_OnlyTypingOneFormOfASplitTenseIsSplit()
    {
        var poder = Poder();

        Assert.Multiple(() =>
        {
            Assert.That(poder.PartsOf(ScenarioType.Present), Is.EqualTo(new[] { ConjugationPart.Regular, ConjugationPart.Irregular }));
            Assert.That(poder.PartsOf(ScenarioType.Preterite), Is.EqualTo(new[] { ConjugationPart.All }));
            Assert.That(poder.PartsOf(ScenarioType.PresentEndings), Is.EqualTo(new[] { ConjugationPart.All }));
            Assert.That(poder.PartsOf(ScenarioType.Card), Is.EqualTo(new[] { ConjugationPart.All }));
            Assert.That(TestData.Ciudad().PartsOf(ScenarioType.Card), Is.EqualTo(new[] { ConjugationPart.All }));
        });
    }

    [Test]
    public void RecordAnswer_IrregularPart_IsKeptApart()
    {
        var poder = Poder();

        poder.RecordAnswer(ScenarioType.Present, false, _clock.Now, ConjugationPart.Irregular);
        poder.RecordAnswer(ScenarioType.Present, true, _clock.Now, ConjugationPart.Regular);

        Assert.Multiple(() =>
        {
            Assert.That(poder.GetProgress(ScenarioType.Present, ConjugationPart.Irregular)!.Strength, Is.EqualTo(0));
            Assert.That(poder.GetProgress(ScenarioType.Present, ConjugationPart.Regular)!.Strength, Is.EqualTo(1));
            // The regular part is where the tense's progress was always kept.
            Assert.That(poder.GetProgress(ScenarioType.Present), Is.SameAs(poder.Progress[ScenarioType.Present]));
            Assert.That(poder.IrregularProgress.Keys, Is.EqualTo(new[] { ScenarioType.Present }));
        });
    }

    [Test]
    public void GetProgress_ANonVerbHasOnlyOneStore()
    {
        var noun = TestData.Ciudad();
        noun.RecordAnswer(ScenarioType.Card, true, _clock.Now, ConjugationPart.Irregular);

        Assert.That(noun.GetProgress(ScenarioType.Card), Is.SameAs(noun.GetProgress(ScenarioType.Card, ConjugationPart.Irregular)));
    }

    [Test]
    public void ProgressFor_SplitTense_HasEveryPart()
    {
        var poder = Poder();
        poder.RecordAnswer(ScenarioType.Present, true, _clock.Now, ConjugationPart.Irregular);
        poder.RecordAnswer(ScenarioType.Present, true, _clock.Now, ConjugationPart.Regular);
        var noun = TestData.Ciudad();
        noun.RecordAnswer(ScenarioType.Card, true, _clock.Now);

        Assert.Multiple(() =>
        {
            Assert.That(poder.ProgressFor(ScenarioType.Present).Count(), Is.EqualTo(2));
            Assert.That(poder.ProgressFor(ScenarioType.Preterite), Is.Empty);
            // A noun answered under one name only counts once.
            Assert.That(noun.ProgressFor(ScenarioType.Card).Count(), Is.EqualTo(1));
        });
    }

    [Test]
    public void ProgressFor_FormsEditedSoTheTenseIsNoLongerSplit_KeepsTheIrregularPart()
    {
        var poder = Poder();
        poder.RecordAnswer(ScenarioType.Present, false, _clock.Now, ConjugationPart.Irregular);

        // Edited to regular forms: the tense is no longer split, but the answers were still given.
        poder.PresentConjugations = ["podo", "podes", "pode", "podemos", "poden"];

        Assert.Multiple(() =>
        {
            Assert.That(poder.PartsOf(ScenarioType.Present), Is.EqualTo(new[] { ConjugationPart.All }));
            Assert.That(poder.ProgressFor(ScenarioType.Present),
                Is.EqualTo(new[] { poder.IrregularProgress[ScenarioType.Present] }));
            Assert.That(LearnStats.BuildRow(poder).Attempts, Is.EqualTo(1));
            Assert.That(poder.IsNew, Is.False);
            Assert.That(LearnSession.GetExercises(new LearnLibrary { Verbs = [poder] }, PresentOnly).Select(e => e.Key),
                Is.EqualTo(new[] { "Verb:poder:Present" }));
        });
    }

    [Test]
    public void IsNewAndFirstSeen_CountTheIrregularPart()
    {
        var poder = Poder();
        poder.RecordAnswer(ScenarioType.Present, false, _clock.Now, ConjugationPart.Irregular);

        Assert.Multiple(() =>
        {
            Assert.That(poder.IsNew, Is.False);
            Assert.That(poder.FirstSeen, Is.EqualTo(_clock.Now));
            Assert.That(poder.OverallIndex, Is.EqualTo(0));
        });
    }

    [Test]
    public void IrregularProgress_Null_BecomesEmpty()
    {
        var poder = Poder();
        poder.IrregularProgress = null!;

        Assert.That(poder.IrregularProgress, Is.Empty);
    }

    [Test]
    public void Json_KeepsTheIrregularPartAndDropsWhatHandEditingBroke()
    {
        const string json = """
            {
              "Verbs": [{
                "BaseValue": "poder", "Translation": "can",
                "PresentConjugations": ["puedo", "puedes", "puede", "podemos", "pueden"],
                "IrregularProgress": {
                  "Present": { "Recent": [null, { "At": "2026-09-01T10:00:00", "Correct": true }], "Attempts": 1 },
                  "Preterite": null
                }
              }]
            }
            """;

        var library = JsonSerializer.Deserialize<LearnLibrary>(json, JsonFileStore<LearnLibrary>.Options)!;
        library.OnDeserialized();
        var saved = JsonSerializer.Serialize(library, JsonFileStore<LearnLibrary>.Options);

        Assert.Multiple(() =>
        {
            var poder = library.Verbs.Single();
            Assert.That(poder.IrregularProgress.Keys, Is.EqualTo(new[] { ScenarioType.Present }));
            Assert.That(poder.IrregularProgress[ScenarioType.Present].Recent, Has.Count.EqualTo(1));
            Assert.That(saved, Does.Contain("\"IrregularProgress\""));
            Assert.That(saved, Does.Not.Contain("AllProgress"));
        });
    }

    [Test]
    public void BuildRow_ASplitTenseReadsAsOneScenario()
    {
        var poder = Poder();
        poder.RecordAnswer(ScenarioType.Present, true, _clock.Now.AddDays(-2), ConjugationPart.Regular);
        poder.RecordAnswer(ScenarioType.Present, false, _clock.Now.AddDays(-1), ConjugationPart.Irregular);
        poder.RecordAnswer(ScenarioType.Present, false, _clock.Now, ConjugationPart.Irregular);
        poder.RecordAnswer(ScenarioType.Gerund, true, _clock.Now.AddDays(-3));

        var row = LearnStats.BuildRow(poder);

        Assert.Multiple(() =>
        {
            Assert.That(row.Breakdown.Single(b => b.Type == ScenarioType.Present),
                Is.EqualTo(new ScenarioStat(ScenarioType.Present, 1.0 / 3, 3)));
            Assert.That(row.Attempts, Is.EqualTo(4));
            Assert.That(row.LastPracticed, Is.EqualTo(_clock.Now));
            // The split tense is one scenario: it weighs the same as the gerund.
            Assert.That(row.OverallIndex, Is.EqualTo((1.0 / 3 + 1) / 2).Within(1e-9));
        });
    }

    // --- Scenarios ---

    [Test]
    public void Create_APartTheTenseIsNotPracticedIn_Throws()
    {
        var factory = new ScenarioFactory(new FakeRandom(), new LearnLibrary());

        Assert.Multiple(() =>
        {
            Assert.That(() => factory.Create(Poder(), ScenarioType.Present, Direction.Mixed),
                Throws.ArgumentException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("part"));
            Assert.That(() => factory.Create(TestData.Hablar(), ScenarioType.Present, Direction.Mixed, ConjugationPart.Irregular),
                Throws.ArgumentException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("part"));
        });
    }

    [TestCase(ConjugationPart.Irregular, 0, "yo", "puedo")]
    [TestCase(ConjugationPart.Irregular, 99, "ustedes", "pueden")]
    [TestCase(ConjugationPart.Regular, 0, "nosotros", "podemos")]
    [TestCase(ConjugationPart.Regular, 1, "nosotras", "podemos")]
    public void Create_AsksOnlyThePersonsOfThePart(ConjugationPart part, int roll, string subject, string form)
    {
        var scenario = (TypedScenario)new ScenarioFactory(new FakeRandom(roll), new LearnLibrary())
            .Create(Poder(), ScenarioType.Present, Direction.Mixed, part);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Part, Is.EqualTo(part));
            Assert.That(scenario.PromptDetail, Is.EqualTo(subject));
            Assert.That(scenario.ExpectedAnswers[0], Is.EqualTo(form));
        });
    }

    [Test]
    public void Create_NamesTheFamilyWithTheLibrarysOtherVerbs()
    {
        // The duplicate poder is the verb itself and the duplicate volver is named once; the rest are kept to three.
        var library = new LearnLibrary
        {
            Verbs =
            [
                Poder(), Volver(), Poder(), TestData.Hablar(), Volver(),
                VerbFamiliesTests.Verb("contar", "cuento cuentas cuenta contamos cuentan"),
                VerbFamiliesTests.Verb("dormir", "duermo duermes duerme dormimos duermen"),
                VerbFamiliesTests.Verb("morir", "muero mueres muere morimos mueren")
            ]
        };

        var scenario = new ScenarioFactory(new FakeRandom(), library)
            .Create(library.Verbs[0], ScenarioType.Present, Direction.Mixed, ConjugationPart.Irregular);

        Assert.That(scenario.Notes[^1], Is.EqualTo(new Irregularity(IrregularityKind.IrregularPresent,
            "Stem change o→ue in every form except nosotros (puedo, puedes, podemos), like volver, contar, dormir.")));
    }

    [Test]
    public void Create_AFamilyOfOne_NamesNoOtherVerb()
    {
        var library = new LearnLibrary { Verbs = [Poder()] };

        var scenario = new ScenarioFactory(new FakeRandom(), library)
            .Create(library.Verbs[0], ScenarioType.PreteriteEndings, Direction.Mixed);

        Assert.That(scenario.Notes.Select(n => n.Reason), Has.Some.EqualTo(
            "New stem pud- with the endings -e, -iste, -o, -imos, -ieron and no accents (pude, pudo)."));
    }

    [TestCase(ScenarioType.Card)]
    [TestCase(ScenarioType.Fill)]
    public void Create_NotAConjugation_HasNoFamily(ScenarioType type)
    {
        var poder = Poder();

        var scenario = new ScenarioFactory(new FakeRandom(), new LearnLibrary { Verbs = [poder, Volver()] })
            .Create(poder, type, Direction.EnglishToSpanish);

        Assert.That(scenario.Notes, Is.EqualTo(Irregularities.For(poder, type)));
    }

    [Test]
    public void Create_OneOfAKind_HasNoFamily()
    {
        var ser = VerbFamiliesTests.Verb("ser", "soy eres es somos son");

        var scenario = new ScenarioFactory(new FakeRandom(), new LearnLibrary { Verbs = [ser] })
            .Create(ser, ScenarioType.Present, Direction.Mixed);

        Assert.That(scenario.Notes.Select(n => n.Kind), Is.EqualTo(new[] { IrregularityKind.IrregularPresent }));
    }

    // --- Session ---

    [Test]
    public void GetExercises_SplitsAPartlyIrregularTense()
    {
        var library = new LearnLibrary { Verbs = [Poder(), TestData.Hablar()] };

        var keys = LearnSession.GetExercises(library, PresentOnly).Select(e => e.Key);

        Assert.That(keys, Is.EqualTo(new[] { "Verb:poder:Present:Regular", "Verb:poder:Present:Irregular", "Verb:hablar:Present" }));
    }

    [Test]
    public void Record_CountsForThePartAsked()
    {
        var library = new LearnLibrary { Verbs = [Poder()] };
        var session = CreateSession(library, PresentOnly);
        var scenario = new ScenarioFactory(new FakeRandom(), library)
            .Create(library.Verbs[0], ScenarioType.Present, Direction.Mixed, ConjugationPart.Irregular);

        session.Record(scenario, false);

        Assert.Multiple(() =>
        {
            Assert.That(library.Verbs[0].GetProgress(ScenarioType.Present, ConjugationPart.Irregular)!.Attempts, Is.EqualTo(1));
            Assert.That(library.Verbs[0].GetProgress(ScenarioType.Present, ConjugationPart.Regular), Is.Null);
        });
    }

    [Test]
    public void Next_TheIrregularPartOfATensePracticedWhole_IsDue()
    {
        // What progress from before the split looks like: the whole tense, answered right and not due for weeks.
        var poder = Poder();
        for (var i = 0; i < 5; i++)
        {
            poder.RecordAnswer(ScenarioType.Present, true, _clock.Now);
        }
        var library = new LearnLibrary { Verbs = [poder, TestData.Hablar()] };

        var next = CreateSession(library, PresentOnly).Next();

        Assert.Multiple(() =>
        {
            Assert.That(next!.Unit, Is.SameAs(poder));
            Assert.That(next.Part, Is.EqualTo(ConjugationPart.Irregular));
        });
    }

    [Test]
    public void Next_TheIrregularPartWaitsBehindWhatIsOverdue()
    {
        var poder = Poder();
        poder.RecordAnswer(ScenarioType.Present, true, _clock.Now);
        var volver = Answered(Volver(), ScenarioType.Preterite, 1, 5);
        var library = new LearnLibrary { Verbs = [poder, volver] };
        var settings = PresentOnly with { VerbScenarioTypes = [ScenarioType.Present, ScenarioType.Preterite] };

        var next = CreateSession(library, settings).Next();

        Assert.Multiple(() =>
        {
            Assert.That(next!.Unit, Is.SameAs(volver));
            Assert.That(next.Type, Is.EqualTo(ScenarioType.Preterite));
        });
    }

    [Test]
    public void Next_ARegularPartWithoutAnswers_LeavesTheIrregularPartUnasked()
    {
        // A hand-edited file may hold progress that was never answered; it says nothing about the irregular forms.
        // poder is known from its card, so it isn't new either; hablar, never met, should come first.
        var poder = Poder();
        poder.RecordAnswer(ScenarioType.Card, true, _clock.Now);
        poder.Progress[ScenarioType.Present] = new LearnProgress();
        var library = new LearnLibrary { Verbs = [poder, TestData.Hablar()] };

        var next = CreateSession(library, PresentOnly).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("hablar"));
    }

    // --- Known rules ---

    /// <summary>hablar, mirar and tomar, each right in the preterite three times running, the last <paramref name="daysAgo"/> days ago.</summary>
    private List<Verb> SolidArVerbs(int daysAgo = 0) =>
        new[] { "hablar", "mirar", "tomar" }.Select(v => Answered(Ar(v), ScenarioType.Preterite, LearnSession.KnownRuleStrength, daysAgo)).ToList();

    [Test]
    public void KnownRules_EnoughSolidVerbs_KnowTheRule()
    {
        Assert.That(LearnSession.KnownRules(SolidArVerbs()), Is.EquivalentTo(new[] { "Preterite:ar" }));
    }

    [Test]
    public void KnownRules_TooFewSolidVerbs_IsEmpty()
    {
        var verbs = SolidArVerbs();
        verbs[2] = Answered(Ar("tomar"), ScenarioType.Preterite, LearnSession.KnownRuleStrength - 1, 0);

        Assert.That(LearnSession.KnownRules(verbs), Is.Empty);
    }

    [Test]
    public void KnownRules_TheSameVerbTwice_CountsOnce()
    {
        var verbs = SolidArVerbs();
        var again = Ar("hablar");
        again.BaseValue = " Hablar ";
        verbs[2] = Answered(again, ScenarioType.Preterite, LearnSession.KnownRuleStrength, 0);

        Assert.That(LearnSession.KnownRules(verbs), Is.Empty);
    }

    [Test]
    public void KnownRules_ASlipInTheRule_ForgetsIt()
    {
        var verbs = SolidArVerbs();
        verbs.Add(Answered(Ar("llevar"), ScenarioType.Preterite, 4, 0, lastRight: false));

        Assert.That(LearnSession.KnownRules(verbs), Is.Empty);
    }

    [Test]
    public void KnownRules_ASlipOnTheRegularPartOfASplitTense_ForgetsTheRuleToo()
    {
        var verbs = new List<LearnUnit>
        {
            Answered(VerbFamiliesTests.Verb("comer", "como comes come comemos comen"), ScenarioType.Present, 3, 0),
            Answered(VerbFamiliesTests.Verb("beber", "bebo bebes bebe bebemos beben"), ScenarioType.Present, 3, 0),
            Answered(VerbFamiliesTests.Verb("deber", "debo debes debe debemos deben"), ScenarioType.Present, 3, 0)
        };
        var poder = Poder();
        poder.RecordAnswer(ScenarioType.Present, false, _clock.Now, ConjugationPart.Regular);

        Assert.Multiple(() =>
        {
            Assert.That(LearnSession.KnownRules(verbs), Is.EquivalentTo(new[] { "Present:er" }));
            Assert.That(LearnSession.KnownRules([..verbs, poder]), Is.Empty);
        });
    }

    [Test]
    public void KnownRules_TheRegularPartOfASplitTense_IsNoEvidence()
    {
        var verbs = SolidArVerbs().Take(2).Cast<LearnUnit>().ToList();
        var poder = Poder();
        for (var i = 0; i < 3; i++)
        {
            poder.RecordAnswer(ScenarioType.Preterite, true, _clock.Now);
        }
        var pensar = VerbFamiliesTests.Verb("pensar", "pienso piensas piensa pensamos piensan");
        for (var i = 0; i < 3; i++)
        {
            pensar.RecordAnswer(ScenarioType.Present, true, _clock.Now, ConjugationPart.Regular);
        }

        Assert.That(LearnSession.KnownRules([..verbs, poder, pensar, TestData.Ciudad()]), Is.Empty);
    }

    [Test]
    public void KnownRules_ProgressWithoutAnswers_IsNeitherSolidNorASlip()
    {
        // A hand-edited file may hold a progress with no answers, or a broken one the loader has not cleaned yet.
        var empty = Ar("llevar");
        empty.Progress[ScenarioType.Preterite] = new LearnProgress { Strength = LearnSession.KnownRuleStrength };
        var broken = Ar("dejar");
        broken.Progress[ScenarioType.Preterite] = new LearnProgress { Recent = [null!] };

        Assert.Multiple(() =>
        {
            Assert.That(LearnSession.KnownRules([..SolidArVerbs(), broken]), Is.EquivalentTo(new[] { "Preterite:ar" }));
            // With no answers it still counts as solid: the strength is all there is to go on.
            Assert.That(LearnSession.KnownRules([..SolidArVerbs().Take(2), empty]), Is.EquivalentTo(new[] { "Preterite:ar" }));
        });
    }

    [Test]
    public void KnownRules_ASlipAnsweredRightAgain_KnowsTheRuleAgain()
    {
        var llevar = Ar("llevar");
        llevar.RecordAnswer(ScenarioType.Preterite, true, _clock.Now);
        llevar.RecordAnswer(ScenarioType.Preterite, false, _clock.Now);
        llevar.RecordAnswer(ScenarioType.Preterite, true, _clock.Now);

        Assert.That(LearnSession.KnownRules([..SolidArVerbs(), llevar]), Is.EquivalentTo(new[] { "Preterite:ar" }));
    }

    [Test]
    public void KnownRules_ASlipInOneRule_KeepsTheOthers()
    {
        var comer = Answered(VerbFamiliesTests.Verb("comer", "como comes come comemos comen"), ScenarioType.Present, 2, 0,
            lastRight: false);

        Assert.That(LearnSession.KnownRules([..SolidArVerbs(), comer]), Is.EquivalentTo(new[] { "Preterite:ar" }));
    }

    [Test]
    public void KnownRules_ASlipOnTheIrregularPart_KeepsTheRule()
    {
        // puedo breaks the rule, so getting it wrong says nothing about the -er present.
        var verbs = new[] { "comer", "beber", "deber" }
            .Select(v => Answered(VerbFamiliesTests.Verb(v, $"{v[..^2]}o {v[..^2]}es {v[..^2]}e {v[..^2]}emos {v[..^2]}en"),
                ScenarioType.Present, 3, 0))
            .ToList();
        var poder = Poder();
        poder.RecordAnswer(ScenarioType.Present, false, _clock.Now, ConjugationPart.Irregular);

        Assert.That(LearnSession.KnownRules([..verbs, poder]), Is.EquivalentTo(new[] { "Present:er" }));
    }

    [TestCase(ScenarioType.PresentEndings, "PresentEndings:ar")]
    [TestCase(ScenarioType.PreteriteEndings, "PreteriteEndings:ar")]
    public void KnownRules_TheEndingsDrill_HasRulesOfItsOwn(ScenarioType type, string rule)
    {
        var verbs = new[] { "hablar", "mirar", "tomar" }.Select(v => Answered(Ar(v), type, 3, 0));

        Assert.That(LearnSession.KnownRules(verbs), Is.EquivalentTo(new[] { rule }));
    }

    [Test]
    public void KnownRules_TypingTheForms_TeachesNothingAboutTheEndingsDrill()
    {
        Assert.That(LearnSession.KnownRules(SolidArVerbs()), Does.Not.Contain("PreteriteEndings:ar"));
    }

    // --- Suggested sessions ---

    [Test]
    public void IsDue_TheIrregularPartOfATensePracticedWhole_IsDue()
    {
        var poder = Poder();
        poder.RecordAnswer(ScenarioType.Present, true, _clock.Now);
        var parts = LearnSession.GetExercises(new LearnLibrary { Verbs = [poder] }, PresentOnly);

        Assert.That(parts.Select(e => (e.Part, LearnSession.IsDue(e, _clock.Now, new HashSet<string>()))),
            Is.EquivalentTo(new[] { (ConjugationPart.Regular, false), (ConjugationPart.Irregular, true) }));
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public void IsDue_AVerbOfAKnownRule_WaitsLonger(bool ruleKnown, bool expected)
    {
        // Right once two days ago: due after a day as usual, after three once the rule is known.
        var exercise = new Exercise(Answered(Ar("llevar"), ScenarioType.Preterite, 1, 2), ScenarioType.Preterite);
        IReadOnlySet<string> rules = ruleKnown ? new HashSet<string> { "Preterite:ar" } : new HashSet<string>();

        Assert.That(LearnSession.IsDue(exercise, _clock.Now, rules), Is.EqualTo(expected));
    }

    [Test]
    public void IsDue_NeverAnswered_IsNotDue()
    {
        Assert.That(LearnSession.IsDue(new Exercise(Poder(), ScenarioType.Present, ConjugationPart.Irregular),
            _clock.Now, new HashSet<string>()), Is.False);
    }

    [Test]
    public void IsDue_Null_Throws()
    {
        var exercise = new Exercise(Poder(), ScenarioType.Present, ConjugationPart.Regular);
        Assert.Multiple(() =>
        {
            Assert.That(() => LearnSession.IsDue(null!, _clock.Now, new HashSet<string>()),
                Throws.ArgumentNullException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("exercise"));
            Assert.That(() => LearnSession.IsDue(exercise, _clock.Now, null!),
                Throws.ArgumentNullException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("knownRules"));
        });
    }

    [Test]
    public void DueSession_TakesTheIrregularPartAndLeavesAVerbOfAKnownRuleWaiting()
    {
        var poder = Poder();
        poder.RecordAnswer(ScenarioType.Present, true, _clock.Now);
        var llevar = Answered(Ar("llevar"), ScenarioType.Preterite, 1, 2);
        var library = new LearnLibrary { Verbs = [poder, llevar, ..SolidArVerbs()] };
        var settings = PresentOnly with { VerbScenarioTypes = [ScenarioType.Present, ScenarioType.Preterite] };
        var session = new LearnSession(library, settings, new ScenarioFactory(new FakeRandom(), library), new FakeRandom(),
            _clock, SessionFocus.Due);

        var first = session.Next()!;
        session.Record(first, true);

        Assert.Multiple(() =>
        {
            Assert.That((first.Unit, first.Part), Is.EqualTo(((LearnUnit)poder, ConjugationPart.Irregular)));
            Assert.That(session.Next(), Is.Null);
        });
    }

    [Test]
    public void Suggest_CountsTheIrregularPartAsDueButNotAVerbOfAKnownRule()
    {
        var poder = Poder();
        poder.RecordAnswer(ScenarioType.Present, true, _clock.Now);
        var llevar = Answered(Ar("llevar"), ScenarioType.Preterite, 1, 2);
        var library = new LearnLibrary { Verbs = [poder, llevar, ..SolidArVerbs()] };
        var settings = PresentOnly with { VerbScenarioTypes = [ScenarioType.Present, ScenarioType.Preterite] };

        var due = SessionSuggester.Suggest(library, settings, _clock.Now).Single(s => s.Kind == SuggestionKind.Due);

        Assert.That(due.WordCount, Is.EqualTo(1));
    }

    [Test]
    public void KnownRules_Null_Throws()
    {
        Assert.That(() => LearnSession.KnownRules(null!), Throws.ArgumentNullException);
    }

    [Test]
    public void Next_AVerbOfAKnownRule_WaitsThreeTimesAsLong()
    {
        // llevar was right once two days ago, so it came due yesterday; tener is new and has no rule to follow.
        var llevar = Answered(Ar("llevar"), ScenarioType.Preterite, 1, 2);
        var tener = TestData.Tener();
        var withRule = new LearnLibrary { Verbs = [..SolidArVerbs(), llevar, tener] };
        var withoutRule = new LearnLibrary { Verbs = [Answered(Ar("llevar"), ScenarioType.Preterite, 1, 2), TestData.Tener()] };

        Assert.Multiple(() =>
        {
            Assert.That(CreateSession(withRule, PreteriteOnly).Next()!.Unit, Is.SameAs(tener));
            Assert.That(CreateSession(withoutRule, PreteriteOnly).Next()!.Unit.BaseValue, Is.EqualTo("llevar"));
        });
    }

    [Test]
    public void Next_AVerbOfAKnownRule_IsDueOnceTheLongerWaitIsOver()
    {
        // Right once three days ago: due after a day as usual, after three once stretched, which is now.
        var llevar = Answered(Ar("llevar"), ScenarioType.Preterite, 1, 3);
        var library = new LearnLibrary { Verbs = [..SolidArVerbs(), llevar, TestData.Tener()] };

        Assert.That(CreateSession(library, PreteriteOnly).Next()!.Unit, Is.SameAs(llevar));
    }

    [TestCase(SessionOrder.LeastRecentlyPracticed, "llevar")]
    [TestCase(SessionOrder.LeastLearned, "dejar")]
    public void Next_TwoVerbsOfAKnownRuleNotDue_FollowTheOrder(SessionOrder order, string expected)
    {
        // Neither is due once stretched. llevar was practiced longest ago; dejar was right less often.
        var llevar = Answered(Ar("llevar"), ScenarioType.Preterite, 1, 2);
        var dejar = Ar("dejar");
        dejar.RecordAnswer(ScenarioType.Preterite, false, _clock.Now);
        dejar.RecordAnswer(ScenarioType.Preterite, true, _clock.Now);
        // The expected verb comes first and the random source picks the last candidate, so a tie can't pass.
        List<Verb> pair = expected == "llevar" ? [llevar, dejar] : [dejar, llevar];
        var library = new LearnLibrary { Verbs = [..pair, ..SolidArVerbs()] };

        var next = CreateSession(library, PreteriteOnly with { Order = order }, new FakeRandom(99)).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo(expected));
    }

    [Test]
    public void Next_ARuleKnownFromAnotherTopic_StillWaitsLonger()
    {
        // The solid verbs are in a topic this session leaves out: knowing a rule doesn't depend on the topic.
        var solid = SolidArVerbs();
        solid.ForEach(v => v.Topics = ["work"]);
        var llevar = Answered(Ar("llevar"), ScenarioType.Preterite, 1, 2);
        llevar.Topics = ["home"];
        var tener = TestData.Tener();
        tener.Topics = ["home"];
        var library = new LearnLibrary { Verbs = [llevar, tener, ..solid], Topics = ["work", "home"] };

        var next = CreateSession(library, PreteriteOnly with { Topics = ["home"] }).Next();

        Assert.That(next!.Unit, Is.SameAs(tener));
    }

    [Test]
    public void Next_AKnownVerbsUnaskedTenseOfAKnownRule_ComesBeforeNewWordsOverTheLimit()
    {
        var llevar = Ar("llevar");
        llevar.RecordAnswer(ScenarioType.Card, true, _clock.Now);
        var library = new LearnLibrary { Verbs = [TestData.Tener(), llevar, ..SolidArVerbs()] };

        var next = CreateSession(library, PreteriteOnly with { NewWordsPerDay = 0, Order = SessionOrder.LeastLearned }).Next();

        Assert.That(next!.Unit, Is.SameAs(llevar));
    }

    [Test]
    public void Next_AKnownVerbsUnaskedTenseOfAKnownRule_WaitsBehindNewWords()
    {
        // llevar is known from its card; its preterite, never asked, follows a rule the user knows.
        var llevar = Ar("llevar");
        llevar.RecordAnswer(ScenarioType.Card, true, _clock.Now);
        var tener = TestData.Tener();
        var library = new LearnLibrary { Verbs = [..SolidArVerbs(), llevar, tener] };

        Assert.That(CreateSession(library, PreteriteOnly).Next()!.Unit, Is.SameAs(tener));
    }

    [Test]
    public void Next_ANewVerbOfAKnownRule_StillGoesByTheDaysNewWords()
    {
        // The day has no room for new words, so llevar, never met, waits behind the reviews that are not due.
        var llevar = Ar("llevar");
        var library = new LearnLibrary { Verbs = [llevar, ..SolidArVerbs()] };

        var next = CreateSession(library, PreteriteOnly with { NewWordsPerDay = 0 }).Next();

        Assert.That(next!.Unit.BaseValue, Is.AnyOf("hablar", "mirar", "tomar"));
    }

    [Test]
    public void Next_ADueDateAtTheEndOfTime_DoesNotOverflowWhenStretched()
    {
        var llevar = Ar("llevar");
        llevar.Progress[ScenarioType.Preterite] = new LearnProgress { Attempts = 1, Strength = 7, DueAt = DateTime.MaxValue };
        var library = new LearnLibrary { Verbs = [..SolidArVerbs(), llevar] };

        Assert.That(() => CreateSession(library, PreteriteOnly).Next(), Throws.Nothing);
    }

    [Test]
    public void IndexOf_MergesTheRecentAnswersOfEveryPart()
    {
        var right = new LearnProgress();
        right.Record(true, _clock.Now);
        var wrong = new LearnProgress();
        wrong.Record(false, _clock.Now);
        wrong.Record(false, _clock.Now);

        Assert.Multiple(() =>
        {
            Assert.That(LearnProgress.IndexOf([right, wrong]), Is.EqualTo(1.0 / 3));
            Assert.That(LearnProgress.IndexOf([new LearnProgress()]), Is.Null);
            Assert.That(() => LearnProgress.IndexOf(null!),
                Throws.ArgumentNullException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("parts"));
        });
    }
}
