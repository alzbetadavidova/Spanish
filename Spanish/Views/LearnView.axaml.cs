using System;
using Avalonia.Controls;

namespace Spanish.Views;

public partial class LearnView : UserControl
{
    /// <summary>Wide enough for the settings pane's two columns; past this it stops growing.</summary>
    private const double SettingsPaneWidth = 600;

    public LearnView()
    {
        InitializeComponent();

        // Keeps the settings pane to the width there is. A fixed 600 hangs off the side of a phone,
        // and a style class would only switch between two widths; this stays right at every size.
        SizeChanged += (_, _) =>
        {
            Settings.OpenPaneLength = Math.Min(SettingsPaneWidth, Bounds.Width);
            Suggestions.OpenPaneLength = Math.Min(SettingsPaneWidth, Bounds.Width);
        };
    }
}
