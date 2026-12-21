using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using Spanish.Core;
using Spanish.ViewModels;

// See MainApplication.cs for why this is namespace Spanish.
namespace Spanish;

/// <summary>
/// The daily reminder as an inexact repeating alarm. Inexact on purpose: a nudge to practise does
/// not need to land on the minute, and exact alarms cost an extra permission the user has to grant
/// by hand in system settings.
/// </summary>
public sealed class AndroidReminderScheduler(Context context) : IReminderScheduler
{
    public const int PermissionRequestCode = 4201;

    public bool IsSupported => true;

    /// <summary>Allowed both at runtime (Android 13+) and in the app's notification settings.</summary>
    public bool CanNotify =>
        (!OperatingSystem.IsAndroidVersionAtLeast(33)
         || ContextCompat.CheckSelfPermission(context, Manifest.Permission.PostNotifications) == Permission.Granted)
        && NotificationsEnabled(context);

    public Task<bool> RequestPermissionAsync()
    {
        // Before Android 13 there is no runtime permission, only the switch in system settings.
        if (!OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            return Task.FromResult(NotificationsEnabled(context));
        }

        return ContextCompat.CheckSelfPermission(context, Manifest.Permission.PostNotifications) == Permission.Granted
            ? Task.FromResult(NotificationsEnabled(context))
            : MainActivity.RequestNotificationPermissionAsync();
    }

    public void Schedule(TimeOnly at) => Schedule(context, at);

    public void Cancel()
    {
        Alarms(context).Cancel(AlarmIntent(context));
    }

    /// <summary>Whether the user has left this app's notifications switched on in system settings.</summary>
    public static bool NotificationsEnabled(Context context) =>
        NotificationManagerCompat.From(context) is { } manager && manager.AreNotificationsEnabled();

    /// <summary>Static so the boot receiver can set the alarm again without an app around it.</summary>
    public static void Schedule(Context context, TimeOnly at)
    {
        var first = new DateTimeOffset(ReminderSchedule.NextOccurrence(DateTime.Now, at)).ToUnixTimeMilliseconds();
        Alarms(context).SetInexactRepeating(AlarmType.RtcWakeup, first, AlarmManager.IntervalDay, AlarmIntent(context));
    }

    private static AlarmManager Alarms(Context context) =>
        (AlarmManager)context.GetSystemService(Context.AlarmService)!;

    /// <summary>The same intent every time, so a new schedule replaces the old one rather than adding to it.</summary>
    private static PendingIntent AlarmIntent(Context context) =>
        PendingIntent.GetBroadcast(context, 0, new Intent(context, typeof(ReminderReceiver)),
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;
}

/// <summary>Posts the daily reminder when the alarm goes off, reading the library to say what is due.</summary>
[BroadcastReceiver(Exported = false)]
public class ReminderReceiver : BroadcastReceiver
{
    private const string ChannelId = "reminders";
    private const int NotificationId = 1;

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null)
        {
            return;
        }

        // Reading the library takes longer than a receiver is allowed on the main thread.
        var pending = GoAsync();
        Task.Run(() =>
        {
            try
            {
                Post(context, Compose());
            }
            catch (Exception e)
            {
                // The top of a background job nobody awaits: anything else - a hand-edited file
                // with a hole in it, a platform error - would fault the task unseen and lose the
                // day's reminder. It was asked for every day, so it still goes, without the count.
                global::Android.Util.Log.Warn("Spanish", $"Reminder fell back to the plain text: {e}");
                try
                {
                    Post(context, ReminderMessage.Build([]));
                }
                catch (Exception again)
                {
                    global::Android.Util.Log.Error("Spanish", $"Reminder not shown: {again}");
                }
            }
            finally
            {
                pending?.Finish();
            }
        });
    }

    /// <summary>
    /// Reads the files directly rather than through JsonFileStore: that one moves a damaged file
    /// aside, which is the app's call to make while the user is looking, not a background job's.
    /// A file that cannot be read still gets a reminder, just without the count.
    /// </summary>
    private static ReminderText Compose()
    {
        try
        {
            var library = Read<LearnLibrary>(AppPaths.Library) ?? new LearnLibrary();
            var settings = Read<SessionSettings>(AppPaths.Settings) ?? new SessionSettings();
            return ReminderMessage.Build(SessionSuggester.Suggest(library, settings, DateTime.Now));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            global::Android.Util.Log.Warn("Spanish", $"Reminder without a count: {e.Message}");
            return ReminderMessage.Build([]);
        }
    }

    private static T? Read<T>(string path) where T : class =>
        File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonFileStore<T>.Options) : null;

    private static void Post(Context context, ReminderText text)
    {
        if (NotificationManagerCompat.From(context) is not { } manager || !manager.AreNotificationsEnabled())
        {
            return;
        }

        manager.CreateNotificationChannel(
            new NotificationChannelCompat.Builder(ChannelId, NotificationManagerCompat.ImportanceDefault)
                .SetName("Daily reminder")!
                .Build());

        var open = new Intent(context, typeof(MainActivity))
            .PutExtra(MainActivity.OpenSuggestionsExtra, true)
            .SetFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop);
        var tap = PendingIntent.GetActivity(context, 0, open,
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);

        var notification = new NotificationCompat.Builder(context, ChannelId)
            .SetSmallIcon(global::Spanish.Android.Resource.Drawable.ic_notification)!
            .SetContentTitle(text.Title)!
            .SetContentText(text.Body)!
            .SetContentIntent(tap)!
            .SetAutoCancel(true)!
            .Build()!;
        manager.Notify(NotificationId, notification);
    }
}

/// <summary>
/// Alarms do not survive a restart or an update of the app, so this sets the reminder again
/// after either, if the user had it on.
/// </summary>
[BroadcastReceiver(Exported = true)]
[IntentFilter([Intent.ActionBootCompleted, Intent.ActionMyPackageReplaced])]
public class RescheduleReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null
            || intent?.Action is not (Intent.ActionBootCompleted or Intent.ActionMyPackageReplaced))
        {
            return;
        }

        try
        {
            var preferences = File.Exists(AppPaths.Preferences)
                ? JsonSerializer.Deserialize<AppPreferences>(File.ReadAllText(AppPaths.Preferences), JsonFileStore<AppPreferences>.Options)
                : null;
            if (preferences is { RemindersEnabled: true })
            {
                AndroidReminderScheduler.Schedule(context, preferences.ReminderTime);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // Nothing to show this to; the reminder comes back the next time the app is opened.
            global::Android.Util.Log.Warn("Spanish", $"Reminder not rescheduled: {e.Message}");
        }
    }
}
