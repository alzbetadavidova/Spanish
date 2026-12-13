using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace Spanish.Views;

/// <summary>
/// Picks a font size for the practised prompt from how long it is, so a short word stays large and
/// a long one shrinks instead of pushing the answer box off the screen.
/// <para>
/// A numeral prompt can run to "catorce de marzo de dos mil noventa y uno a las nueve de la noche",
/// which at the headline size wraps to five lines and leaves no room for the box - worst of all
/// with the keyboard up, where barely half the screen is left. Character count is a rough proxy
/// for how many lines the text will take, but it only has to be monotonic to be useful here.
/// </para>
/// <para>
/// Pass <c>line</c> as the converter parameter for a matching line height. Keeping both on one
/// converter is what stops the two from drifting apart.
/// </para>
/// </summary>
public class PromptSizeConverter : IValueConverter
{
    /// <summary>Longest prompt that still fits at each size, paired with the size to use.</summary>
    private static readonly (int MaxLength, double FontSize)[] Steps =
    [
        (18, 40),
        (34, 32),
        (60, 26),
        (int.MaxValue, 21),
    ];

    /// <summary>Line height as a multiple of the font size. Tighter than the default, because a
    /// wrapped prompt reads as one phrase rather than as separate lines.</summary>
    private const double LineHeightRatio = 1.2;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var length = (value as string)?.Length ?? 0;
        var fontSize = 21d;

        foreach (var step in Steps)
        {
            if (length <= step.MaxLength)
            {
                fontSize = step.FontSize;
                break;
            }
        }

        return string.Equals(parameter as string, "line", StringComparison.Ordinal)
            ? Math.Round(fontSize * LineHeightRatio)
            : fontSize;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
