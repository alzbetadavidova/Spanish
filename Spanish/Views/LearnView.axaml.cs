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

    /// <summary>
    /// On a phone either pane fills the screen, so Back is how a user expects to leave it. Without
    /// this Back leaves the app instead. Only a pane that is open swallows it.
    /// </summary>
    private void OnBackRequested(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not LearnViewModel learn)
        {
            return;
        }

        if (learn.IsSuggestionsOpen)
        {
            learn.IsSuggestionsOpen = false;
            e.Handled = true;
        }
        else if (learn.IsSettingsOpen)
        {
            learn.IsSettingsOpen = false;
            e.Handled = true;
        }
    }
}
