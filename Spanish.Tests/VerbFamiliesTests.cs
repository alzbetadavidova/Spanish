using Spanish.Core;

namespace Spanish.Tests;

public class VerbFamiliesTests
{
    /// <summary>A verb with the given present and preterite forms, each written as one space-separated string.</summary>
    internal static Verb Verb(string infinitive, string present = "", string preterite = "") => new()
    {
        BaseValue = infinitive,
        Translation = "x",
        PresentConjugations = Forms(present),
        PreteriteConjugations = Forms(preterite)
    };

    private static string[] Forms(string forms) =>
        forms.Length == 0 ? Core.Verb.EmptyConjugations() : forms.Split(' ');

    [TestCase(ScenarioType.Present, VerbTense.Present)]
    [TestCase(ScenarioType.PresentEndings, VerbTense.Present)]
    [TestCase(ScenarioType.Preterite, VerbTense.Preterite)]
    [TestCase(ScenarioType.PreteriteEndings, VerbTense.Preterite)]
    [TestCase(ScenarioType.Gerund, null)]
    [TestCase(ScenarioType.Card, null)]
    public void TenseOf_MapsConjugationScenarios(ScenarioType type, VerbTense? expected)
    {
        Assert.That(VerbFamilies.TenseOf(type), Is.EqualTo(expected));
    }

    [Test]
    public void IrregularPersonsOfAndRuleOf_NullVerb_Throw()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => VerbFamilies.IrregularPersons(null!, VerbTense.Present), Throws.ArgumentNullException);
            Assert.That(() => VerbFamilies.Of(null!, VerbTense.Present), Throws.ArgumentNullException);
            Assert.That(() => VerbFamilies.RuleOf(null!, ScenarioType.Present, ConjugationPart.All), Throws.ArgumentNullException);
        });
    }

    [Test]
    public void IrregularPersons_ListsThePersonsThatBreakTheRule()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VerbFamilies.IrregularPersons(TestData.Tener(), VerbTense.Present), Is.EqualTo(new[] { 0, 1, 2, 4 }));
            Assert.That(VerbFamilies.IrregularPersons(TestData.Hablar(), VerbTense.Present), Is.Empty);
        });
    }

    [Test]
    public void IrregularPersons_IncompleteTenseOrNoInfinitive_IsEmpty()
    {
        var notInfinitive = TestData.Tener();
        notInfinitive.BaseValue = "tengo";

        Assert.Multiple(() =>
        {
            Assert.That(VerbFamilies.IrregularPersons(Verb("tener"), VerbTense.Present), Is.Empty);
            Assert.That(VerbFamilies.IrregularPersons(notInfinitive, VerbTense.Present), Is.Empty);
        });
    }

    [Test]
    public void PartsOf_SplitsOnlyATenseThatIsPartlyIrregular()
    {
        var ser = Verb("ser", "soy eres es somos son");

        Assert.Multiple(() =>
        {
            Assert.That(VerbFamilies.PartsOf(TestData.Tener(), VerbTense.Present),
                Is.EqualTo(new[] { ConjugationPart.Regular, ConjugationPart.Irregular }));
            Assert.That(VerbFamilies.PartsOf(TestData.Hablar(), VerbTense.Present), Is.EqualTo(new[] { ConjugationPart.All }));
            Assert.That(VerbFamilies.PartsOf(ser, VerbTense.Present), Is.EqualTo(new[] { ConjugationPart.All }));
        });
    }

    [TestCase(ConjugationPart.All, new[] { 0, 1, 2, 3, 4 })]
    [TestCase(ConjugationPart.Irregular, new[] { 0, 1, 2, 4 })]
    [TestCase(ConjugationPart.Regular, new[] { 3 })]
    public void PersonsOf_ThePersonsOfThePart(ConjugationPart part, int[] expected)
    {
        Assert.That(VerbFamilies.PersonsOf(TestData.Tener(), VerbTense.Present, part), Is.EqualTo(expected));
    }

    [Test]
    public void RuleOf_RegularTense_NamesTheTypeAndTheConjugation()
    {
        var comer = Verb("comer", "como comes come comemos comen", "comí comiste comió comimos comieron");
        var vivir = Verb("vivir", "vivo vives vive vivimos viven");
        // Only the accent tells this made-up -ír verb from an -ir one; it follows the -ir rule.
        var abrir = Verb("abrír", "abro abres abre abrimos abren");

        Assert.Multiple(() =>
        {
            Assert.That(VerbFamilies.RuleOf(TestData.Hablar(), ScenarioType.Present, ConjugationPart.All), Is.EqualTo("Present:ar"));
            Assert.That(VerbFamilies.RuleOf(TestData.Hablar(), ScenarioType.Preterite, ConjugationPart.All), Is.EqualTo("Preterite:ar"));
            Assert.That(VerbFamilies.RuleOf(TestData.Hablar(), ScenarioType.PresentEndings, ConjugationPart.All),
                Is.EqualTo("PresentEndings:ar"));
            Assert.That(VerbFamilies.RuleOf(comer, ScenarioType.Present, ConjugationPart.All), Is.EqualTo("Present:er"));
            Assert.That(VerbFamilies.RuleOf(comer, ScenarioType.Preterite, ConjugationPart.All), Is.EqualTo("Preterite:er-ir"));
            // -er and -ir share their preterite endings, and so the rule.
            Assert.That(VerbFamilies.RuleOf(Verb("vivir", preterite: "viví viviste vivió vivimos vivieron"),
                ScenarioType.Preterite, ConjugationPart.All), Is.EqualTo("Preterite:er-ir"));
            Assert.That(VerbFamilies.RuleOf(vivir, ScenarioType.Present, ConjugationPart.All), Is.EqualTo("Present:ir"));
            Assert.That(VerbFamilies.RuleOf(abrir, ScenarioType.Present, ConjugationPart.All), Is.EqualTo("Present:ir"));
        });
    }

    [Test]
    public void RuleOf_TheRegularPartOfASplitTense_FollowsTheRule()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VerbFamilies.RuleOf(TestData.Tener(), ScenarioType.Present, ConjugationPart.Regular), Is.EqualTo("Present:er"));
            Assert.That(VerbFamilies.RuleOf(TestData.Tener(), ScenarioType.Present, ConjugationPart.Irregular), Is.Null);
            Assert.That(VerbFamilies.RuleOf(TestData.Tener(), ScenarioType.Present, ConjugationPart.All), Is.Null);
        });
    }

    [Test]
    public void RuleOf_NoRuleToFollow_IsNull()
    {
        var notInfinitive = TestData.Hablar();
        notInfinitive.BaseValue = "habla";

        Assert.Multiple(() =>
        {
            // No regular part where the tense is not split.
            Assert.That(VerbFamilies.RuleOf(TestData.Hablar(), ScenarioType.Present, ConjugationPart.Regular), Is.Null);
            Assert.That(VerbFamilies.RuleOf(TestData.Hablar(), ScenarioType.Card, ConjugationPart.All), Is.Null);
            Assert.That(VerbFamilies.RuleOf(TestData.Hablar(), ScenarioType.Gerund, ConjugationPart.All), Is.Null);
            Assert.That(VerbFamilies.RuleOf(TestData.Ciudad(), ScenarioType.Present, ConjugationPart.All), Is.Null);
            Assert.That(VerbFamilies.RuleOf(Verb("hablar"), ScenarioType.Present, ConjugationPart.All), Is.Null);
            Assert.That(VerbFamilies.RuleOf(notInfinitive, ScenarioType.Present, ConjugationPart.All), Is.Null);
        });
    }

    [Test]
    public void Of_NothingToExplain_IsNull()
    {
        var notInfinitive = TestData.Tener();
        notInfinitive.BaseValue = "tengo";

        Assert.Multiple(() =>
        {
            Assert.That(VerbFamilies.Of(TestData.Hablar(), VerbTense.Present), Is.Null);
            Assert.That(VerbFamilies.Of(Verb("tener"), VerbTense.Present), Is.Null);
            Assert.That(VerbFamilies.Of(notInfinitive, VerbTense.Present), Is.Null);
        });
    }

    [TestCase("hacer", "hago haces hace hacemos hacen", "Present:yo-go", "Only yo is irregular: it ends in -go (hago)")]
    [TestCase("parecer", "parezco pareces parece parecemos parecen", "Present:yo-zco", "Only yo is irregular: it ends in -zco (parezco)")]
    [TestCase("ver", "veo ves ve vemos ven", "Present:yo", "Only yo is irregular (veo)")]
    [TestCase("poder", "puedo puedes puede podemos pueden", "Present:o-ue",
        "Stem change o→ue in every form except nosotros (puedo, puedes, podemos)")]
    [TestCase("querer", "quiero quieres quiere queremos quieren", "Present:e-ie",
        "Stem change e→ie in every form except nosotros (quiero, quieres, queremos)")]
    [TestCase("jugar", "juego juegas juega jugamos juegan", "Present:u-ue",
        "Stem change u→ue in every form except nosotros (juego, juegas, jugamos)")]
    [TestCase("pedir", "pido pides pide pedimos piden", "Present:e-i",
        "Stem change e→i in every form except nosotros (pido, pides, pedimos)")]
    [TestCase("seguir", "sigo sigues sigue seguimos siguen", "Present:e-i",
        "Stem change e→i in every form except nosotros (sigo, sigues, seguimos)")]
    [TestCase("tener", "tengo tienes tiene tenemos tienen", "Present:e-ie+yo-go",
        "Stem change e→ie in every form except nosotros, and yo ends in -go (tengo, tienes, tenemos)")]
    // Made up, to show a stem change can come with a -zco yo too.
    [TestCase("conocer", "conozco conueces conuece conocemos conuecen", "Present:o-ue+yo-zco",
        "Stem change o→ue in every form except nosotros, and yo ends in -zco (conozco, conueces, conocemos)")]
    [TestCase("Tener", "Tengo Tienes Tiene Tenemos Tienen", "Present:e-ie+yo-go",
        "Stem change e→ie in every form except nosotros, and yo ends in -go (tengo, tienes, tenemos)")]
    public void Of_Present_NamesTheFamily(string infinitive, string forms, string key, string description)
    {
        Assert.That(VerbFamilies.Of(Verb(infinitive, forms), VerbTense.Present), Is.EqualTo(new VerbFamily(key, description)));
    }

    // ser: one of a kind, nosotros included. estar: the accent is not a stem change. oír: nosotros breaks the rule too.
    // poder with yo pudo: a stem change, but a yo that is no family's.
    [TestCase("ser", "soy eres es somos son")]
    [TestCase("estar", "estoy estás está estamos están")]
    [TestCase("oír", "oigo oyes oye oímos oyen")]
    [TestCase("poder", "pudo puedes puede podemos pueden")]
    public void Of_Present_OneOfAKind_IsNull(string infinitive, string forms)
    {
        Assert.That(VerbFamilies.Of(Verb(infinitive, forms), VerbTense.Present), Is.Null);
    }

    [TestCase("tener", "tuve tuviste tuvo tuvimos tuvieron", "Preterite:strong",
        "New stem tuv- with the endings -e, -iste, -o, -imos, -ieron and no accents (tuve, tuvo)")]
    [TestCase("hacer", "hice hiciste hizo hicimos hicieron", "Preterite:strong",
        "New stem hic- with the endings -e, -iste, -o, -imos, -ieron and no accents (hice, hizo)")]
    [TestCase("decir", "dije dijiste dijo dijimos dijeron", "Preterite:strong-j",
        "New stem dij- with the endings -e, -iste, -o, -imos, -eron and no accents (dije, dijeron)")]
    [TestCase("leer", "leí leíste leyó leímos leyeron", "Preterite:i-y", "i becomes y in él and ellos (leyó, leyeron)")]
    [TestCase("oír", "oí oíste oyó oímos oyeron", "Preterite:i-y", "i becomes y in él and ellos (oyó, oyeron)")]
    [TestCase("pedir", "pedí pediste pidió pedimos pidieron", "Preterite:e-i",
        "Stem change e→i in él and ellos only (pidió, pidieron)")]
    [TestCase("dormir", "dormí dormiste durmió dormimos durmieron", "Preterite:o-u",
        "Stem change o→u in él and ellos only (durmió, durmieron)")]
    [TestCase("dar", "di diste dio dimos dieron", "Preterite:ar-with-er-endings",
        "Takes the -er/-ir endings, without accents (di, dio)")]
    [TestCase("ver", "vi viste vio vimos vieron", "Preterite:no-accent", "No accent on the one-syllable forms (vi, vio)")]
    public void Of_Preterite_NamesTheFamily(string infinitive, string forms, string key, string description)
    {
        Assert.That(VerbFamilies.Of(Verb(infinitive, preterite: forms), VerbTense.Preterite),
            Is.EqualTo(new VerbFamily(key, description)));
    }

    // ser: one of a kind. tener/tuveron: a strong stem with -eron, but tuv does not end in j.
    // decir/dijieran: a j stem with no family's ellos. sentir/sentó: él and ellos differ, but not by a stem change.
    // pedir/pidó: él misses the stem change's ending. pedir/pidieran: él changes and ellos breaks the rule another way.
    // pedir/pidí: yo changes too, which the él-and-ellos family never does.
    // creer/creyó, creeron: él looks like i→y, ellos doesn't. ir/e: a yo that is only the ending.
    [TestCase("ser", "fui fuiste fue fuimos fueron")]
    [TestCase("tener", "tuve tuviste tuvo tuvimos tuveron")]
    [TestCase("decir", "dije dijiste dijo dijimos dijieran")]
    [TestCase("sentir", "sentí sentiste sentó sentimos sentaron")]
    [TestCase("pedir", "pedí pediste pidó pedimos pidieron")]
    [TestCase("pedir", "pedí pediste pidió pedimos pidieran")]
    [TestCase("pedir", "pidí pediste pidió pedimos pidieron")]
    [TestCase("creer", "creí creíste creyó creímos creeron")]
    [TestCase("ir", "e iste o imos ieron")]
    public void Of_Preterite_OneOfAKind_IsNull(string infinitive, string forms)
    {
        Assert.That(VerbFamilies.Of(Verb(infinitive, preterite: forms), VerbTense.Preterite), Is.Null);
    }
}
