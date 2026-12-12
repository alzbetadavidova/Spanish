using System.Globalization;
using Spanish.Views;

namespace Spanish.Tests;

public class PromptSizeConverterTests
{
    private static object Size(string? prompt, string? parameter = null) =>
        new PromptSizeConverter().Convert(prompt, typeof(double), parameter, CultureInfo.InvariantCulture);

    [TestCase("el gato", 40)]
    [TestCase("dieciocho", 40)]
    [TestCase("la mesa pequeña y azul", 32)]
    [TestCase("el veintidós de abril de dos mil", 32)]
    [TestCase("catorce de marzo de dos mil noventa y uno", 26)]
    public void Convert_ShortensAsThePromptGrows(string prompt, double expected)
    {
        Assert.That(Size(prompt), Is.EqualTo(expected));
    }

    [Test]
    public void Convert_TheWorstRealPrompt_GetsTheSmallestSize()
    {
        // The numeral date that crowded the answer box off the screen on a phone.
        const string worst = "catorce de marzo de dos mil noventa y uno a las nueve de la noche";

        Assert.That(worst.Length, Is.GreaterThan(60), "the step boundary this test relies on");
        Assert.That(Size(worst), Is.EqualTo(21));
    }

    [TestCase(18, 40)]
    [TestCase(19, 32)]
    [TestCase(34, 32)]
    [TestCase(35, 26)]
    [TestCase(60, 26)]
    [TestCase(61, 21)]
    public void Convert_StepsExactlyAtItsBoundaries(int length, double expected)
    {
        Assert.That(Size(new string('a', length)), Is.EqualTo(expected));
    }

    [Test]
    public void Convert_LineParameter_GivesAMatchingLineHeight()
    {
        Assert.That(Size("el gato", "line"), Is.EqualTo(48));
        Assert.That(Size(new string('a', 100), "line"), Is.EqualTo(25));
    }

    [TestCase(null)]
    [TestCase("")]
    public void Convert_NothingToMeasure_StaysAtTheLargestSize(string? prompt)
    {
        Assert.That(Size(prompt), Is.EqualTo(40));
    }

    [Test]
    public void Convert_AnUnknownParameter_IsTreatedAsFontSize()
    {
        Assert.That(Size("el gato", "something else"), Is.EqualTo(40));
    }

    [Test]
    public void ConvertBack_IsNotSupported()
    {
        Assert.Throws<NotSupportedException>(() =>
            new PromptSizeConverter().ConvertBack(40d, typeof(string), null, CultureInfo.InvariantCulture));
    }
}
