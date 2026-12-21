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
    // ScreenLayout and SmallestScreenSize cover split screen and folding, which would otherwise
    // restart it too, and with it any notification prompt that was showing.
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode
                           | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize,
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

        // Asynchronous continuations, so the view model does not carry on inside Android's callback.
        _permission = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        ActivityCompat.RequestPermissions(_current, [Manifest.Permission.PostNotifications],
            AndroidReminderScheduler.PermissionRequestCode);
        return _permission.Task;
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _current = this;
        // Not on a restore, and not when reopened from Recents: Android hands back the intent the
        // app was first started with, extra and all, and neither is the user tapping a reminder.
        if (savedInstanceState is null
            && Intent is { } intent
            && !intent.Flags.HasFlag(ActivityFlags.LaunchedFromHistory))
        {
            HandleIntent(intent);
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
            // Only when the app is really going away. A recreated activity is handed the answer to
            // a prompt that was showing, so the wait carries over to it; answering false here
            // would flip the switch back even when the user taps Allow.
            if (IsFinishing)
            {
                _permission?.TrySetResult(false);
            }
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

    /// <summary>Acts on a tapped reminder once: the extra is taken off so nothing replays it.</summary>
    private static void HandleIntent(Intent? intent)
    {
        if (intent?.GetBooleanExtra(OpenSuggestionsExtra, false) == true)
        {
            intent.RemoveExtra(OpenSuggestionsExtra);
            PlatformServices.SuggestionRequests.Request();
        }
    }
}
