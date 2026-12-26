using Spanish.Core;
using Spanish.ViewModels;

namespace Spanish.Tests.ViewModels;

public class VerbFormsTableViewModelTests
{
    private const string Missing = VerbFormsTableViewModel.Missing;
    private const string Separator = VerbFormsTableViewModel.Separator;

    [Test]
    public void Constructor_ListsEveryPersonWithEveryTenseAndTheGerund()
    {
        var table = new VerbFormsTableViewModel(TestData.Hablar());

        Assert.Multiple(() =>
        {
            Assert.That(table.Rows, Is.EqualTo(new[]
            {
                new VerbFormRow("yo", "hablo", "hablé", "hablaba"),
                new VerbFormRow("tú", "hablas", "hablaste", "hablabas"),
                new VerbFormRow("él / ella / usted", "habla", "habló", "hablaba"),
                new VerbFormRow("nosotros / nosotras", "hablamos", "hablamos", "hablábamos"),
                new VerbFormRow("ellos / ellas / ustedes", "hablan", "hablaron", "hablaban")
            }));
            Assert.That(table.Gerund, Is.EqualTo("hablando"));
        });
    }

    [Test]
    public void Constructor_LinesHoldEachTenseInPersonOrder()
    {
        var verb = TestData.Hablar();
        verb.PreteriteConjugations = Verb.EmptyConjugations();

        var table = new VerbFormsTableViewModel(verb);

        Assert.That(table.Lines, Is.EqualTo(new[]
        {
            new VerbTenseLine("Present", string.Join(Separator, "hablo", "hablas", "habla", "hablamos", "hablan")),
            new VerbTenseLine("Preterite", string.Join(Separator, Enumerable.Repeat(Missing, 5))),
            new VerbTenseLine("Imperfect", string.Join(Separator, "hablaba", "hablabas", "hablaba", "hablábamos", "hablaban"))
        }));
    }

    [Test]
    public void Constructor_MissingTense_ShowsDashes()
    {
        var verb = TestData.Hablar();
        verb.PresentConjugations = Verb.EmptyConjugations();

        var table = new VerbFormsTableViewModel(verb);

        Assert.Multiple(() =>
        {
            Assert.That(table.Rows.Select(r => r.Present), Is.All.EqualTo(Missing));
            Assert.That(table.Rows[0].Preterite, Is.EqualTo("hablé"));
        });
    }

    [Test]
    public void Constructor_ShortArrayFromAHandEditedFile_ShowsDashesForTheRest()
    {
        var verb = TestData.Hablar();
        verb.PreteriteConjugations = [" hablé "];

        var table = new VerbFormsTableViewModel(verb);

        Assert.That(table.Rows.Select(r => r.Preterite), Is.EqualTo(new[] { "hablé", Missing, Missing, Missing, Missing }));
    }

    [Test]
    public void Constructor_OnlyAGerund_ShowsDashesForEveryPerson()
    {
        var verb = new Verb { BaseValue = "hablar", NonPersonalGerund = " hablando " };

        var table = new VerbFormsTableViewModel(verb);

        Assert.Multiple(() =>
        {
            Assert.That(table.Rows.Select(r => (r.Present, r.Preterite, r.Imperfect)), Is.All.EqualTo((Missing, Missing, Missing)));
            Assert.That(table.Gerund, Is.EqualTo("hablando"));
        });
    }

    [Test]
    public void Constructor_NoGerund_ShowsADash()
    {
        var verb = TestData.Hablar();
        verb.NonPersonalGerund = " ";

        Assert.That(new VerbFormsTableViewModel(verb).Gerund, Is.EqualTo(Missing));
    }

    [Test]
    public void Constructor_NullVerb_Throws()
    {
        Assert.That(() => new VerbFormsTableViewModel(null!), Throws.ArgumentNullException);
    }
}
