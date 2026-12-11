using Avalonia;
using Avalonia.Headless;
using Spanish.Tests.UiTests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace Spanish.Tests.UiTests;

/// <summary>
/// Starts the real application headless for the UI tests, so they run against the same styles,
/// resources and control templates the shipped app uses rather than a stand-in. Nothing is drawn
/// to a screen and no lifetime is set up, which is what keeps the app's own startup - and the real
/// library and settings files behind it - out of the way.
/// </summary>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<Spanish.App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
