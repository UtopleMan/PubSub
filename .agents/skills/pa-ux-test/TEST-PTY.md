# Terminal UI: test-pty

[test-pty](https://github.com/UtopleMan/test-pty) runs the TUI under a real pseudo-terminal (`forkpty`), interprets its escape sequences into a virtual `Screen`, and lets the test wait on output instead of sleeping. It runs on **Unix only** (macOS, Linux): on Windows, `PtyBackends.Create()` throws, so tag these tests for a Unix lane.

## Reference it

Add the [TestPty](https://www.nuget.org/packages/TestPty/) package to `Ux.Tui`:

```sh
dotnet add src/Tests/Ux.Tui package TestPty --version 0.1.0
```

## Launch against the stub

Start the TUI's executable with a fixed size, `TERM` and environment, the stub wired in through that environment, and a `CaptureDirectory` so a failed wait leaves `capture.raw` and `capture.txt` behind. Disposing the session kills the program.

```csharp
using PtySession pty = PtySession.Start(new PtyOptions(appPath)
{
    Size = (120, 40),
    Term = "xterm-256color",
    Environment = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Backend__BaseAddress"] = stub.BaseAddress.ToString(),
        ["LANG"] = "en_US.UTF-8",
        ["TZ"] = "UTC",
    },
    CaptureDirectory = Path.Combine(AppContext.BaseDirectory, "captures", nameof(Checkout_shows_discount_line_when_code_is_valid)),
});
```

Layout criteria hold only at a stated size, so give each size the spec names its own test. `Resize` tells the program the window changed, but the virtual screen keeps its starting size, so start a new session for each size instead.

## Drive and wait

- Send keys with `pty.Send(...)` and the `Keys` constants (`Keys.Enter`, `Keys.Up`, `Keys.CtrlC`). Send mouse input with `Mouse` reports, or with `ClickAt("Apply", until: s => ...)`, which finds the text on screen and clicks it.
- After each action, wait for the expected result: `WaitForScreen(s => s.Find("−$10.00") is not null, "the discount line")`. A full-screen TUI with a spinner, clock or other animation never goes quiet, so `WaitForIdle` there only times out.
- `WaitFor(text)` searches the raw output stream, which suits a line-oriented program. For a full-screen TUI, assert on `Screen`.

## Assert

Use `Screen.Find`, `FindAll` and `FindBox(BoxGlyphs.Rounded)` to locate things, rather than hard-coded rows the layout will move. Assert on what is there:

```csharp
ScreenPosition line = pty.Screen.Find("Discount")
    ?? throw new Xunit.Sdk.XunitException(pty.Screen.ToText());
Assert.Contains("−$10.00", pty.Screen.Row(line.Row), StringComparison.Ordinal);

CellAttributes style = pty.Screen.Cell(line.Row, line.Column).Attributes;
Assert.True(style.IsBold);
Assert.Equal(expectedRgb, style.ForegroundColor.ToRgb());
```

Assert that `Screen.UnhandledSequences` is empty when the TUI's drawing is under test: an escape sequence the harness didn't interpret means the virtual screen may differ from what a real terminal shows.

## Capture

For a TUI, the screenshot is the **screen**. `Screen.ToText()` gives the character grid. Make it the baseline with `MatchBaseline(pty.Screen.ToText())`: a text baseline diffs line by line and needs no image tolerance.

When a criterion concerns styling (highlight, colour, bold), add a style baseline as well. Write one line per row, giving each run of identical `CellAttributes` with its colour from `ToRgb()`, so a colour change shows up as a text diff.

When the criterion is about the look the user sees (colour, box drawing, alignment), also render the cells to a PNG with a bundled monospace font, and inspect that image as step 4 of the skill describes. test-pty draws no pixels itself.
