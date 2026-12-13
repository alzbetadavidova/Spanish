using Android.App;
using Android.Content.PM;
using Android.Views;
using Avalonia.Android;

// See MainApplication.cs for why this is namespace Spanish.
namespace Spanish;

[Activity(
    Label = "Spanish",
    Theme = "@style/SpanishTheme",
    MainLauncher = true,
    // Handle these ourselves so a rotation or a theme switch doesn't restart the activity and
    // throw away the practice session in progress.
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode,
    // The typing scenarios put the answer box mid-screen; resizing keeps it above the soft keyboard.
    WindowSoftInputMode = SoftInput.AdjustResize)]
public class MainActivity : AvaloniaMainActivity
{
}
