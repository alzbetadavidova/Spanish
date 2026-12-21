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
    public void ProgressFor_HasEveryPart()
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

        var row = LearnStats.BuildRow(poder);

        Assert.Multiple(() =>
        {
            Assert.That(row.Breakdown.Single(b => b.Type == ScenarioType.Present),
                Is.EqualTo(new ScenarioStat(ScenarioType.Present, 1.0 / 3, 3)));
            Assert.That(row.Attempts, Is.EqualTo(3));
            Assert.That(row.LastPracticed, Is.EqualTo(_clock.Now));
            // The average of the two parts' indexes.
            Assert.That(row.OverallIndex, Is.EqualTo(0.5));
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
                Throws.ArgumentException);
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
        // The duplicate poder is the same verb; contar and the rest are kept to three.
        var library = new LearnLibrary
        {
            Verbs =
            [
                Poder(), Volver(), Poder(), TestData.Hablar(),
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

        Assert.That(scenario.Notes.Select(n => n.Reason), Has.None.Contains("like"));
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

        Assert.That(next!.Unit, Is.SameAs(volver));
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
    public void KnownRules_TooFewSolidVerbs_DoNot()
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
        var llevar = Answered(Ar("llevar"), ScenarioType.Preterite, 1, 4);
        var library = new LearnLibrary { Verbs = [..SolidArVerbs(), llevar, TestData.Tener()] };

        Assert.That(CreateSession(library, PreteriteOnly).Next()!.Unit, Is.SameAs(llevar));
    }

    [Test]
    public void Next_ANewVerbOfAKnownRule_WaitsBehindNewWords()
    {
        var llevar = Ar("llevar");
        var tener = TestData.Tener();
        var library = new LearnLibrary { Verbs = [..SolidArVerbs(), llevar, tener] };

        Assert.That(CreateSession(library, PreteriteOnly).Next()!.Unit, Is.SameAs(tener));
    }
}
