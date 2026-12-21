using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Spanish.ViewModels;

namespace Spanish.Views;

public partial class LearnView : UserControl
{
    /// <summary>Wide enough for the settings pane's two columns; past this the panes stop growing.</summary>
    private const double PaneWidth = 600;

    private TopLevel? _topLevel;

    public LearnView()
    {
        InitializeComponent();

        // Keeps the settings and suggestions panes to the width there is. A fixed 600 hangs off the
        // side of a phone, and a style class would only switch between two widths; this stays right
        // at every size.
        SizeChanged += (_, _) =>
        {
            Settings.OpenPaneLength = Math.Min(PaneWidth, Bounds.Width);
            Suggestions.OpenPaneLength = Math.Min(PaneWidth, Bounds.Width);
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null)
        {
            _topLevel.BackRequested += OnBackRequested;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_topLevel is not null)
        {
            _topLevel.BackRequested -= OnBackRequested;
            _topLevel = null;
        }
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Without this, Back on a phone leaves the app even while a pane fills the screen.</summary>
    private void OnBackRequested(object? sender, RoutedEventArgs e)
    {
        if (DataContext is LearnViewModel learn && learn.CloseOpenPane())
        {
            e.Handled = true;
        }
    }
}
