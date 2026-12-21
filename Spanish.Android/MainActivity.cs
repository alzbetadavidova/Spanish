using System.Runtime.Versioning;
using System.Threading.Tasks;
using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using AndroidX.Core.App;
using Avalonia.Android;

// See MainApplication.cs for why this is namespace Spanish.
namespace Spanish;

[Activity(
    Label = "Spanish",
    Theme = "@style/SpanishTheme",
    MainLauncher = true,
    // A tapped reminder comes back to the running activity through OnNewIntent instead of
    // stacking a second copy of the app on top of it.
    LaunchMode = LaunchMode.SingleTop,
    // Handle these ourselves so a rotation or a theme switch doesn't restart the activity and
    // throw away the practice session in progress.
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode,
    // The typing scenarios put the answer box mid-screen; resizing keeps it above the soft keyboard.
    WindowSoftInputMode = SoftInput.AdjustResize)]
public class MainActivity : AvaloniaMainActivity
{
    public const string OpenSuggestionsExtra = "open_suggestions";

    private static MainActivity? _current;
    private static TaskCompletionSource<bool>? _permission;

    /// <summary>
    /// Shows Android's own "allow notifications?" prompt and waits for the answer. Answers false
    /// when there is no activity to show it from, which only happens if the app is going away.
    /// </summary>
    [SupportedOSPlatform("android33.0")]
    public static Task<bool> RequestNotificationPermissionAsync()
    {
        if (_current is null)
        {
            return Task.FromResult(false);
        }

        // A second tap while the prompt is up waits for the same answer instead of a second prompt.
        if (_permission is { Task.IsCompleted: false } waiting)
        {
            return waiting.Task;
        }

        _permission = new TaskCompletionSource<bool>();
        ActivityCompat.RequestPermissions(_current, [Manifest.Permission.PostNotifications],
            AndroidReminderScheduler.PermissionRequestCode);
        return _permission.Task;
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _current = this;
        // Not on a restore: the extra stays on the intent, and a rotation must not reopen the panel.
        if (savedInstanceState is null)
        {
            HandleIntent(Intent);
        }
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        HandleIntent(intent);
    }

    protected override void OnDestroy()
    {
        if (ReferenceEquals(_current, this))
        {
            _current = null;
            _permission?.TrySetResult(false);
        }
        base.OnDestroy();
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == AndroidReminderScheduler.PermissionRequestCode)
        {
            _permission?.TrySetResult(grantResults is [Permission.Granted, ..]);
        }
    }

    private static void HandleIntent(Intent? intent)
    {
        if (intent?.GetBooleanExtra(OpenSuggestionsExtra, false) == true)
        {
            PlatformServices.SuggestionRequests.Request();
        }
    }
}
