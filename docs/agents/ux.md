# UX Conventions

How this repo's UX tests drive the real UI against a stub backend. Tickets carry **UX criteria** beside their scenarios (`/pa-to-tickets`); `/pa-implement`, `/pa-implement-spec` and the `pa-ux-test` skill turn each into a test whose screenshot is inspected against the spec, then approved as its baseline. `/pa-to-spec` fills in the seam and screens when they are agreed.

A **scenario** carries behaviour; a **UX criterion** carries how that behaviour looks and is reached on screen: a state, an interaction's visible result, copy, layout. Each UX criterion traces to a user story, and no outcome is asserted at both seams.

## UX seam

_Not yet agreed._ The one switch in the UI's composition root that swaps the real backend for the stub in `src/Tests/Shared/Stubs/`, one line per UI:

| UI | Platform project | How the stub is switched on |
|---|---|---|
| Pulse console (Blazor WASM, Playwright) | `src/PubSub.Pulse.Client`, hosted by `src/PubSub.Pulse` | _Not yet agreed_: no hook in `Program.cs` yet |

An in-process UI (Avalonia.Headless) takes a DI hook the test calls; an out-of-process UI (Playwright, FlaUI, Appium) reads an environment variable or launch argument.

**The release build has no route to the stub.** The switch is compiled or honoured only in Debug and test builds; record here how that is enforced and checked.

## Screens

_Not yet agreed._ One screen object per screen, under `Screens/<Topic>/`, named in the glossary's language. List each with the user actions and observations it exposes; reuse one before adding one, and a new one goes here first.

## Captures

Every UX test pins what changes pixels between runs:

- Window or viewport: _size_, scale factor 100%
- Theme: _Light and/or Dark_, set explicitly
- Culture `en-US` and time zone UTC, unless a criterion is about localisation; time from the fake `TimeProvider`
- Fonts: bundled, never system fonts
- Animations and caret blink off

## Lanes

UX tests that need a special host take the matching tag from `docs/agents/gherkin.md` as an xUnit trait (`[Trait("Category", "requires-device")]`). Untagged UX tests run in the fast lane.
