# Avalonia desktop: Avalonia.Headless

Packages: `Avalonia.Headless.XUnit` and `Avalonia.Skia`. Headless runs the real Avalonia app in-process with no display server, so these tests run on any Linux CI host in the fast lane.

## Launch against the stub

Build the test application from the real `App`, rendering through Skia so frames can be captured, and register the stub backend in the same DI container production uses:

```csharp
[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
```

When the app builds its services in `App.OnFrameworkInitializationCompleted`, give the test a way to supply the backend registration (a static hook or a configuration value the composition root reads). That hook is the seam.

## Pin the window

Create the window under test with a fixed `Width` and `Height`, set `RequestedThemeVariant` explicitly, and embed the app's fonts as resources (`avares://`) so text renders the same on every machine.

## Drive and assert

Tests are `[AvaloniaFact]` and run on the UI thread. Find controls by `Name` and drive them with the headless input extensions:

```csharp
[AvaloniaFact]
public void Checkout_shows_discount_line_when_code_is_valid()
{
    var window = new MainWindow { Width = 1280, Height = 800, DataContext = CreateCheckout(stub) };
    window.Show();

    var code = window.FindControl<TextBox>("DiscountCode")!;
    code.Focus();
    window.KeyTextInput("SAVE10");
    window.FindControl<Button>("ApplyDiscount")!.Command!.Execute(null);
    Dispatcher.UIThread.RunJobs();

    Assert.Equal("−$10.00", window.FindControl<TextBlock>("DiscountLine")!.Text);
}
```

Call `Dispatcher.UIThread.RunJobs()` after each action so bindings and async continuations settle before you assert.

## Capture

```csharp
AvaloniaHeadlessPlatform.ForceRenderTimerTick();
using var frame = window.CaptureRenderedFrame()!;
frame.Save(capturePath);
MatchBaseline(capturePath);
```

`CaptureRenderedFrame` captures the whole window. For a region criterion, render the control alone with `RenderTargetBitmap`, or crop the frame.
