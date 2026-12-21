using System;
using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;

// Namespace Spanish, not Spanish.Android: inside a Spanish.Android namespace the compiler resolves
// "Android.App" against it instead of the platform's own Android namespace.
namespace Spanish;

/// <summary>
/// Holds the Avalonia app for the platform. In Avalonia 12 the activity no longer names the
/// <see cref="App"/> type; the Android <c>Application</c> does, and builds the app here.
/// Label and icon stay in AndroidManifest.xml rather than being repeated on the attribute.
/// </summary>
[Application]
public class MainApplication(IntPtr handle, JniHandleOwnership ownership)
    : AvaloniaAndroidApplication<App>(handle, ownership)
{
    public override void OnCreate()
    {
        // Before the base starts the app, so the view models are built with the real scheduler.
        PlatformServices.Reminders = new AndroidReminderScheduler(this);
        base.OnCreate();
    }

    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) =>
        base.CustomizeAppBuilder(builder)
            .WithInterFont();
}
