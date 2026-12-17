---
name: pa-ux-test
description: UX tests in C# that drive the real UI against a stub backend and capture screenshots to verify it against the spec. Use when a change alters what the user sees or does, on web (Playwright), Windows (FlaUI), Avalonia desktop (Avalonia.Headless), mobile (Appium) or TUI (test-pty).
---

# UX tests

A UX test drives the real UI the way a user does, asserts the outcome through the UI's automation tree, and captures a **screenshot** of that state. You then look at the screenshot and check it against the spec before it becomes the **baseline** that later runs compare against. The backend is always a **stub**, so the test runs in isolation and every pixel comes from data the test chose.

This is the UI-facing companion of the `bdd` and `pa-tdd` skills: the same red → green loop, with the UI as the seam. Call the Skill tool with "pa-tdd" for what a good test is and the rules of the loop. Read `GLOSSARY.md` so screen objects and test names use the domain's language, and call the Skill tool with "pa-ui-coding" before changing UI code. Read `docs/agents/ux.md` if it exists: its UX seam, screens and capture settings are this repo's conventions and take precedence over the defaults below.

Read the platform file for each UI the change touches before writing its tests:

| UI | Tool | Reference |
| --- | --- | --- |
| Web | Playwright for .NET | [PLAYWRIGHT.md](PLAYWRIGHT.md) |
| Windows desktop | FlaUI | [FLAUI.md](FLAUI.md) |
| Avalonia desktop (Linux) | Avalonia.Headless | [AVALONIA-HEADLESS.md](AVALONIA-HEADLESS.md) |
| Mobile | Appium | [APPIUM.md](APPIUM.md) |
| Terminal UI | test-pty | [TEST-PTY.md](TEST-PTY.md) |

## 1. List the UX criteria

If confirmed UX criteria already exist (a ticket's), they are the list: skip to step 2.

Otherwise, from the spec, ticket and any mockups, list every **UX criterion**: each screen state the user can reach (empty, loading, populated, error, disabled), each interaction and its visible result, and each piece of copy, layout or styling the spec states. Write each as a test name stating the outcome: `Checkout_shows_discount_line_when_code_is_valid`. A UX criterion carries how behaviour looks and is reached on screen; the behaviour itself is a `bdd` scenario, so no outcome is asserted at both.

Done when every visible state and interaction the spec describes maps to a test name, and the user has confirmed the list. The confirmed list plays the role of `pa-tdd`'s pre-agreed seams.

## 2. Stand up the stub backend

The UI talks to its backend through one boundary: an HTTP base address, or a client interface the app resolves from DI. The test replaces everything behind that boundary with a stub.

- **Reuse first.** Look in `src/Tests/Shared/Stubs/<Topic>/` for a stub of that backend, and extend it. A new stub goes there too, so `Specs` scenarios and UX tests agree on how the backend behaves.
- **One canned state per test.** Each test arranges exactly the responses its criterion needs (a cart with one discounted item, a 500 from the payment endpoint), so the screenshot is fully determined by the test.
- **Wire it through the UX seam.** The UI under test gets the stub's address or implementation the way production gets the real one, through the switch `docs/agents/ux.md` records for that UI: a DI hook for an in-process UI, an environment variable or launch argument for an out-of-process one. When the UI has no such switch yet, add one to its composition root and record it in `docs/agents/ux.md`.
- **The release build has no route to the stub.** Compile or honour the switch only in Debug and test builds, and record in `docs/agents/ux.md` how that is enforced.
- **Fakes for time and identity.** A controllable `TimeProvider` (`Shared/Time/`) and a fixed signed-in user keep dates, greetings and avatars identical on every run.

Done when the UI launches against the stub with no route to a real service (unplug the real endpoint: wrong port, no credentials, and the test still passes), and a release build has no route to the stub.

## 3. One criterion at a time

For each criterion, in order:

1. **Write the test** through a **screen object** (one class per screen, exposing user actions and observations in domain terms: `checkout.ApplyCode("SAVE10")`, `checkout.DiscountLine`). Assert the outcome through the automation tree: text, visibility, enabled state, focus, accessible names. Then capture the screenshot of that state.
2. Run it **red**: it fails on the assertion because the behaviour or element is missing. A launch failure, timeout or missing stub response is not red yet.
3. Implement until the assertion is **green**.
4. **Inspect the screenshot.** Open the captured image (the Read tool displays images) and check it against the spec and mockup point by point: layout, alignment, copy, colours, spacing, truncation, focus ring, and every state the criterion names. Fix the UI and recapture until each point matches.
5. **Approve the baseline.** Only after step 4 passes, accept the captured image as the baseline. State in your report which spec points you checked.

Done when every UX criterion has a green test whose baseline you inspected against the spec, and the platform's full UX suite is green.

## Screenshots and baselines

- **Baseline comparer:** use the one the repo already has. Otherwise write a small `MatchBaseline` helper: it compares the capture against the approved baseline checked in beside the test, and on a difference or a missing baseline writes the capture beside it as `.received` (git-ignored) and fails. Approving a capture is renaming it to the baseline.
- **A baseline is a spec artefact.** A baseline changes only with a UX criterion change, and each changed baseline is inspected as in step 3.4 before it is accepted. When an unrelated test's baseline changes, treat it as a regression to explain, not an image to re-approve.
- **Compare with a small tolerance** for anti-aliasing, and capture the smallest region that shows the criterion: the element or panel, with the full window only for layout criteria.
- **Assertions carry the behaviour; images carry the look.** Every test asserts its outcome through the automation tree as well, so a failure names what broke rather than only that pixels differ.

## Deterministic captures

Pin everything that changes pixels between runs or machines:

- Fixed window or viewport size and scale factor (DPI 100%), light/dark theme set explicitly.
- Fixed culture and time zone (`en-US`, UTC unless the criterion is about localisation), and time from the fake `TimeProvider`.
- Bundled fonts rather than system fonts, where the platform allows.
- Animations, transitions and caret blink off, or wait until they settle.
- Wait on a condition (element visible, spinner gone, network idle), never on a fixed delay.
- Stub data with fixed IDs, names and images: no random or generated values.

## Where UX test files go

One `Ux.<Platform>` project per UI, in the test layout the `pa-tdd` skill lays out. Inside it:

```text
src/Tests/Ux.<Platform>/
├── <Topic>/                # tests: CheckoutTests.cs, with their verified images beside them
├── Screens/<Topic>/        # screen objects: CheckoutScreen.cs
└── Support/                # app launch, stub wiring, capture settings
```

- One project per platform keeps platform-only dependencies (Windows TFM, browsers, emulators) out of the others.
- Tag tests that need a special host with the matching lane from `docs/agents/gherkin.md` as an xUnit trait (`[Trait("Category", "requires-device")]`), and report tests excluded from the local run as not run.

## Anti-patterns

- **Unseen baselines:** approving a captured image without opening it turns the baseline into a record of whatever the code drew, so it can never disagree with the code. The baseline's truth comes from the spec, checked by eye.
- **Pixel-only tests:** a screenshot comparison with no automation assertion fails with a diff image and no reason.
- **Live backends:** a test that reaches a real service captures data you didn't choose and breaks when it changes.
- **Coordinate driving:** clicking at pixel positions breaks with every layout change. Find elements by automation ID or accessible role and name, and add an automation ID to the UI when one is missing.
