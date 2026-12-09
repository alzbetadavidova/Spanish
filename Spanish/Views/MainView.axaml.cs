using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Spanish.ViewModels;

namespace Spanish.Views;

public partial class MainView : UserControl
{
    /// <summary>Below this the side rail doesn't fit, so the nav moves to the bottom.</summary>
    private const double NarrowWidth = 700;

    private const string EnterFullScreenIcon = "M7 14H5v5h5v-2H7v-3zm-2-4h2V7h3V5H5v5zm12 7h-3v2h5v-5h-2v3zM14 5v2h3v3h2V5h-5z";
    private const string ExitFullScreenIcon = "M5 16h3v3h2v-5H5v2zm3-8H5v2h5V5H8v3zm6 11h2v-3h3v-2h-5v5zm2-11V5h-2v5h5V8h-3z";

    private Window? _window;

    public MainView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // Android and the browser hand the view a TopLevel that isn't a Window: there is nothing to
        // resize there, so the toggle goes away rather than sitting dead in the rail.
        _window = TopLevel.GetTopLevel(this) as Window;
        FullScreenToggle.IsVisible = _window is not null;
        if (_window is not null)
        {
            _window.PropertyChanged += OnWindowPropertyChanged;
        }

        SyncFullScreenToggle();
        TryInitialize();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_window is not null)
        {
            _window.PropertyChanged -= OnWindowPropertyChanged;
            _window = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        TryInitialize();
    }

    /// <summary>
    /// Loading is kicked off from whichever happens last, the view attaching or its data context arriving.
    /// <see cref="MainWindowViewModel.InitializeAsync"/> only ever runs once and swallows its own failures.
    /// </summary>
    private void TryInitialize()
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            _ = viewModel.InitializeAsync();
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
        {
            PseudoClasses.Set(":narrow", Bounds.Width < NarrowWidth);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // F11 toggles; Escape only ever leaves full screen, so it can't close a maximised window by accident.
        if (e.Key == Key.F11)
        {
            ToggleFullScreen();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _window?.WindowState == WindowState.FullScreen)
        {
            _window.WindowState = WindowState.Normal;
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }

    private void OnFullScreenToggleClick(object? sender, RoutedEventArgs e) => ToggleFullScreen();

    private void ToggleFullScreen()
    {
        if (_window is not null)
        {
            _window.WindowState =
                _window.WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;
        }
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.WindowStateProperty)
        {
            SyncFullScreenToggle();
        }
    }

    /// <summary>
    /// Keeps the button in step with the window, so F11 and the window manager's own full-screen
    /// controls leave it showing the right state.
    /// </summary>
    private void SyncFullScreenToggle()
    {
        var isFullScreen = _window?.WindowState == WindowState.FullScreen;
        FullScreenToggle.IsChecked = isFullScreen;
        FullScreenIcon.Data = Geometry.Parse(isFullScreen ? ExitFullScreenIcon : EnterFullScreenIcon);
    }
}
