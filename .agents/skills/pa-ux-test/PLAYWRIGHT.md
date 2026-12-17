# Web: Playwright for .NET

Package: `Microsoft.Playwright.Xunit` (brings `Microsoft.Playwright`). Install the browsers once per machine with `pwsh bin/Debug/<tfm>/playwright.ps1 install --with-deps chromium` after the first build.

## Launch against the stub

Host the web app in-process on a real Kestrel port (or start it as a process) with its backend base address pointing at the Shared stub server, then point Playwright at the app's URL. A `WebApplicationFactory` test server has no real socket, so the browser can't reach it: configure Kestrel to listen on `http://127.0.0.1:0` and read back the bound address.

Server-rendered UIs (Blazor Server, Razor Pages) call the backend from the server, so the stub must be wired in the app's configuration. Browser route interception (`Page.RouteAsync`) only sees calls the browser makes, so it doesn't replace that.

## Pin the context

```csharp
public class CheckoutTests : PageTest
{
    public override BrowserNewContextOptions ContextOptions() => new()
    {
        ViewportSize = new() { Width = 1280, Height = 800 },
        DeviceScaleFactor = 1,
        Locale = "en-US",
        TimezoneId = "UTC",
        ColorScheme = ColorScheme.Light,
        ReducedMotion = ReducedMotion.Reduce,
    };
}
```

Run headless Chromium for baselines. Fonts differ between operating systems, so generate and compare baselines on one OS (the CI image), or bundle web fonts with the app.

## Drive and assert

Find elements by role and accessible name, or `GetByTestId`. Web-first assertions wait for the condition themselves:

```csharp
await Page.GetByLabel("Discount code").FillAsync("SAVE10");
await Page.GetByRole(AriaRole.Button, new() { Name = "Apply" }).ClickAsync();
await Expect(Page.GetByTestId("discount-line")).ToHaveTextAsync("−$10.00");
```

## Capture

```csharp
var summary = Page.GetByTestId("order-summary");
byte[] png = await summary.ScreenshotAsync(new() { Animations = ScreenshotAnimations.Disabled, Caret = ScreenshotCaret.Hide });
MatchBaseline(png);
```

Use `Page.ScreenshotAsync(new() { FullPage = true })` for whole-page layout criteria. Playwright for .NET has no built-in screenshot assertion (`ToHaveScreenshot` is JavaScript-only), so the comparison goes through the baseline comparer. `Mask = [locator]` covers regions you can't stabilise, such as third-party widgets.
