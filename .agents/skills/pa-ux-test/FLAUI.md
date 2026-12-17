# Windows desktop: FlaUI

Packages: `FlaUI.UIA3` (brings `FlaUI.Core`). The test project targets `net<version>-windows`.

## Launch against the stub

Start the app's executable with the stub wired through its environment or arguments, and close it after each test:

```csharp
var start = new ProcessStartInfo(appPath)
{
    Environment = { ["Backend__BaseAddress"] = stub.BaseAddress.ToString() },
};
using var app = Application.Launch(start);
using var automation = new UIA3Automation();
var window = app.GetMainWindow(automation, TimeSpan.FromSeconds(10));
```

UI Automation drives a real desktop, so these tests need an interactive, unlocked session at a fixed resolution and 100% scaling. A CI agent running as a service has no desktop: tag the tests for a lane whose host has one.

## Pin the window

Set the window to a fixed size and position before capturing (`window.Patterns.Transform.Pattern.Resize(1280, 800)` and `Move(0, 0)`), and set the app's theme explicitly rather than following the Windows theme.

## Drive and assert

Find elements by `AutomationId`. Add `AutomationProperties.AutomationId` (WPF) or the control's name (WinForms) to the UI when one is missing. Wait with `Retry`, never `Thread.Sleep`:

```csharp
var code = window.FindFirstDescendant(cf => cf.ByAutomationId("DiscountCode")).AsTextBox();
code.Enter("SAVE10");
window.FindFirstDescendant(cf => cf.ByAutomationId("ApplyDiscount")).AsButton().Invoke();

var line = Retry.WhileNull(() => window.FindFirstDescendant(cf => cf.ByAutomationId("DiscountLine")),
    TimeSpan.FromSeconds(5)).Result;
Assert.Equal("−$10.00", line.Name);
```

## Capture

```csharp
using var image = Capture.Element(window.FindFirstDescendant(cf => cf.ByAutomationId("OrderSummary")));
image.ToFile(capturePath);
MatchBaseline(capturePath);
```

`Capture.Element` copies from the screen, so another window on top ends up in the image. Bring the app to the foreground (`window.Focus()`) and keep the mouse pointer off the captured region before capturing.
