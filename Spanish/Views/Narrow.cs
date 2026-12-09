using Avalonia;
using Avalonia.Controls;

namespace Spanish.Views;

/// <summary>
/// Adds or removes the <c>narrow</c> style class on a control as its own width crosses a threshold:
/// <c>views:Narrow.Below="700"</c> on a view's root, then selectors like
/// <c>views|LearnView.narrow SplitView</c>.
/// <para>
/// Each view measures itself rather than asking the window, so a view reflows for the space it
/// actually got - which is what makes the same layouts work on a phone and in a desktop window
/// dragged narrow, and keeps a view that is hosted in a pane honest about its own width.
/// </para>
/// </summary>
public static class Narrow
{
    private const string ClassName = "narrow";

    /// <summary>The width under which the control counts as narrow. Unset (NaN) never matches.</summary>
    public static readonly AttachedProperty<double> BelowProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("Below", typeof(Narrow), double.NaN);

    static Narrow()
    {
        BelowProperty.Changed.AddClassHandler<Control>((control, _) => Watch(control));
    }

    public static void SetBelow(Control control, double value) => control.SetValue(BelowProperty, value);

    public static double GetBelow(Control control) => control.GetValue(BelowProperty);

    private static void Watch(Control control)
    {
        // Re-subscribing is harmless and keeps a second Below assignment from doubling the handler.
        control.SizeChanged -= OnSizeChanged;
        control.SizeChanged += OnSizeChanged;
        Update(control);
    }

    private static void OnSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (sender is Control control)
        {
            Update(control);
        }
    }

    private static void Update(Control control)
    {
        // Width is 0 until the first layout pass. Treating that as "narrow" would class every view
        // narrow on its first frame and then snap, which flickers on a desktop window.
        if (control.Bounds.Width <= 0)
        {
            return;
        }

        control.Classes.Set(ClassName, control.Bounds.Width < GetBelow(control));
    }
}
