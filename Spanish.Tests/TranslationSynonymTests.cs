using Spanish.Core;

namespace Spanish.Tests;

/// <summary>Synonyms of the starter words, and how they reach a library the user already has.</summary>
public class TranslationSynonymTests
{
    private static TypedScenario FillToSpanish(LearnLibrary library, WordKind kind, string word) =>
        (TypedScenario)new ScenarioFactory(new FakeRandom(), library).Create(
            library.Words.Single(w => w.Kind == kind && w.BaseValue == word), ScenarioType.Fill, Direction.EnglishToSpanish);

    [TestCase(WordKind.Noun, "chica", "niña")]
    [TestCase(WordKind.Noun, "apartamento", "piso")]
    [TestCase(WordKind.Noun, "estudiante", "alumno")]
    [TestCase(WordKind.Noun, "negocio", "la empresa")]
    [TestCase(WordKind.Verb, "pensar", "creer")]
    [TestCase(WordKind.Adjective, "feliz", "contento")]
    [TestCase(WordKind.Adjective, "hermoso", "precioso")]
    [TestCase(WordKind.Preposition, "acerca de", "sobre")]
    public void SeedLibrary_ASpanishSynonym_Counts(WordKind kind, string asked, string typed)
    {
        var fill = FillToSpanish(SeedLibrary.Load(), kind, asked);

        Assert.That(AnswerChecker.Check(typed, fill.ExpectedAnswers).Outcome, Is.EqualTo(AnswerOutcome.Correct));
    }

    [TestCase(WordKind.Verb, "ser", "estar")]
    [TestCase(WordKind.Verb, "saber", "conocer")]
    [TestCase(WordKind.Noun, "pez", "pescado")]
    [TestCase(WordKind.Adjective, "corto", "bajo")]
    [TestCase(WordKind.Adjective, "elegante", "inteligente")]
    [TestCase(WordKind.Preposition, "para", "por")]
    public void SeedLibrary_WordsKeptApart_AreStillWrong(WordKind kind, string asked, string typed)
    {
        var fill = FillToSpanish(SeedLibrary.Load(), kind, asked);

        Assert.That(AnswerChecker.Check(typed, fill.ExpectedAnswers).IsCorrect, Is.False);
    }

    [Test]
    public void SeedLibrary_IsOfTheCurrentTranslationsVersion()
    {
        Assert.That(SeedLibrary.Load().TranslationsVersion, Is.EqualTo(LearnLibrary.CurrentTranslationsVersion));
    }

    [Test]
    public void AddMissingTranslations_OnlyAdds()
    {
        var starter = new LearnLibrary
        {
            Nouns =
            [
                new Noun { BaseValue = "hora", Translation = "hour; time (of day)" },
                new Noun { BaseValue = "niña", Translation = "girl (child)" },
                new Noun { BaseValue = "banco", Translation = "bank" }
            ],
            Adjectives = [new Adjective { BaseValue = "bajo", Translation = "short; low" }]
        };
        var library = new LearnLibrary
        {
            Nouns =
            [
                new Noun { BaseValue = "Hora", Translation = "my own; Hour;" },
                new Noun { BaseValue = "niña", Translation = "girl" }, // already accepts what the hinted one does
                new Noun { BaseValue = "banco", Translation = "bench" }, // the user's own meaning
                new Noun { BaseValue = "propia", Translation = "mine" }
            ],
            Prepositions = [new Preposition { BaseValue = "bajo", Translation = "under; low" }] // another kind
        };

        library.AddMissingTranslations(starter);
        library.AddMissingTranslations(starter);

        Assert.Multiple(() =>
        {
            Assert.That(library.Nouns.Select(n => n.Translation),
                Is.EqualTo(new[] { "my own; Hour; time (of day)", "girl", "bench", "mine" }));
            Assert.That(library.Prepositions[0].Translation, Is.EqualTo("under; low"));
            Assert.That(library.TranslationsVersion, Is.EqualTo(LearnLibrary.CurrentTranslationsVersion));
        });
    }
}
