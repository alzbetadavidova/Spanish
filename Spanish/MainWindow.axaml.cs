using Avalonia.Controls;

namespace Spanish;

/// <summary>
/// The desktop window. It only hosts <see cref="Views.MainView"/>; the shell lives there so Android
/// gets the same one.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }
}
