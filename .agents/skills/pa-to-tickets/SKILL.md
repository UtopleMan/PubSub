---
name: pa-to-tickets
description: Break a plan, spec, or the current conversation into a set of tracer-bullet tickets, each carrying Gherkin scenarios and UX criteria as its acceptance criteria and declaring its blocking edges, with an architecture proposal reviewed before they are published to the configured tracker.
disable-model-invocation: true
---

# PA To Tickets

Break a plan, spec, or conversation into a set of **tickets**: tracer-bullet vertical slices, each carrying the **scenarios** and **UX criteria** that define it done and declaring the tickets that **block** it.

The issue tracker and triage label vocabulary should have been provided to you. If not, tell the user to run `/pa-setup`.

## Process

### 1. Gather context

Work from whatever is already in the conversation context. If the user passes a reference (a spec path, an issue number or URL) as an argument, fetch it and read its full body and comments.

Read `docs/agents/gherkin.md` if it exists: its step vocabulary and tags are the language every scenario is written in. Read `docs/agents/ux.md` if it exists: its screens are the language every UX criterion is written in.

### 2. Explore the codebase (optional)

If you have not already explored the codebase, do so to understand the current state of the code. Ticket titles, descriptions and scenarios should use the project's domain glossary vocabulary, and respect ADRs in the area you're touching.

Look for opportunities to prefactor the code to make the implementation easier. "Make the change easy, then make the easy change."

### 3. Draft vertical slices

Break the work into **tracer bullet** tickets.

<vertical-slice-rules>

- Each slice cuts a narrow but COMPLETE path through every layer (schema, API, UI, tests): vertical, NOT a horizontal slice of one layer. The UI layer includes its UX tests
- A completed slice is demoable or verifiable on its own
- Each slice is sized to fit in a single fresh context window
- Any prefactoring should be done first

</vertical-slice-rules>

Give each ticket its **blocking edges**: the other tickets that must complete before it can start. A ticket with no blockers can start immediately.

Give each ticket its **scenarios**: Gherkin that is both the ticket's acceptance criteria and its tests.

- The **happy path**: one scenario for the slice's normal, successful flow.
- Every **edge case**: one scenario per boundary, failure and invalid input the slice handles. The set is complete when every branch in the ticket's behaviour has a scenario that would fail without it.
- Write each scenario to the `bdd` skill's scenario rules, in the step vocabulary and tags of `docs/agents/gherkin.md`. Add a step to the vocabulary only when no existing step expresses it.

Give each ticket its **UX criteria**: the `pa-ux-test` skill's step 1, run here so implementation never has to repeat it. One test name stating the outcome per screen state the slice can reach (empty, loading, populated, error, disabled), per interaction and its visible result, and per piece of copy, layout or styling the spec states, in the screens of `docs/agents/ux.md`. A scenario carries the behaviour, a UX criterion how it looks and is reached on screen; no outcome is asserted at both. The set is complete when every screen state the ticket can reach has a criterion. A ticket that changes nothing the user sees says so: `None: no visible change`.

**Wide refactors are the exception to vertical slicing.** A **wide refactor** is one mechanical change (rename a column, retype a shared symbol) whose **blast radius** fans across the whole codebase, so a single edit breaks thousands of call sites at once and no vertical slice can land green. Don't force it into a tracer bullet; sequence it as **expand–contract**. First expand: add the new form beside the old so nothing breaks. Then migrate the call sites over in batches sized by blast radius (per package, per directory), each batch its own ticket blocked by the expand, keeping CI green batch to batch because the old form still exists. Finally contract: delete the old form once no caller remains, in a ticket blocked by every migrate batch. When even the batches can't stay green alone, keep the sequence but let them share an integration branch that all block a final integrate-and-verify ticket; green is promised only there. A refactor ticket's scenarios are the existing behaviour it must keep green.

### 4. Map examples with the user

This step is the `bdd` skill's **example map**, run once per ticket here so implementation never has to repeat it. Present the proposed breakdown as a numbered list. For each ticket, show:

- **Title**: short descriptive name
- **Blocked by**: which other tickets (if any) must complete first
- **Rules**: the behaviours this ticket makes work, one line each
- **Scenarios**: the scenario titles under each rule, happy path first
- **UX criteria**: the test names, or `None: no visible change`
- **Questions**: every unknown the scenarios surfaced

Ask the user:

- Does the granularity feel right? (too coarse / too fine)
- Are the blocking edges correct: does each ticket only depend on tickets that genuinely gate it?
- Should any tickets be merged or split further?
- Does any ticket miss an edge case, or a screen state?

Iterate until the user approves the breakdown, every rule has a confirmed scenario, every ticket has confirmed UX criteria or a confirmed `None: no visible change`, and no question is open.

### 5. Propose the architecture

Run an **architect subagent** in the foreground to write the **architecture proposal**: an HTML page recommending how the approved tickets change the architecture, with a UML component diagram of every aggregate root and other component, an ER diagram of any schema change, UML class diagrams of added, changed and removed classes with their responsibilities, UML sequence diagrams of new or changed cross-component interactions, and the design decisions behind them, each element tagged with its tickets, built from [ARCHITECTURE-PROPOSAL.md](ARCHITECTURE-PROPOSAL.md). Point it at the approved breakdown, the spec or source it came from, and the feature slug, and tell it to read that file first.

Open the proposal it returns and give the user its absolute path. Send each round of the user's feedback to the same architect subagent, so it keeps its exploration. When feedback changes a ticket's scope, scenarios, UX criteria or blockers, take those tickets back through step 4's approval first, then have the architect revise.

Done when the user approves the proposal and the breakdown it was drawn from.

### 6. Publish the tickets to the configured tracker

Publish the approved tickets with their full scenarios and UX criteria. **How** depends on the tracker `/pa-setup` configured; the tickets are the same either way, only the shape of the blocking edges changes:

- **Local files** → write one file per ticket under `.scratch/<feature-slug>/issues/<NN>-<slug>.md`, numbered from `01` in dependency order (blockers first). Each file's "Blocked by" lists the numbers/titles it depends on. Use the per-ticket file template below: one ticket per file, never a single combined file.
- **A real issue tracker (GitHub, Linear, …)** → publish one issue per ticket in dependency order (blockers first) so each ticket's blocking edges can reference real identifiers. Use the platform's native blocking relationship where it has one; otherwise set each ticket's "Blocked by" to the blocking issues. If the source was an existing issue, make each ticket its sub-issue (tracker doc's operation). Apply the `ready-for-agent` triage label unless instructed otherwise; the tickets are agent-grabbable by construction.

Work the **frontier**: any ticket whose blockers are all done. For a purely linear chain that means top to bottom.

Do NOT close or modify any parent issue.

<local-ticket-template>

# <NN>: <Ticket title>

**What to build:** the end-to-end behaviour this ticket makes work, from the user's perspective, not a layer-by-layer implementation list.

**Blocked by:** the numbers/titles of the tickets that gate this one, or "None (can start immediately)".

**Status:** ready-for-agent

**Architecture (recommended):** `.scratch/<feature-slug>/architecture/index.html`, ticket `T<NN>`.

## Scenarios

```gherkin
Feature: <ticket title>

  Rule: <behaviour>

    Scenario: <happy path outcome>
      Given …
      When …
      Then …

    Scenario: <edge case outcome>
      …
```

## UX criteria

- `<Screen>_shows_<outcome>_when_<state>`

</local-ticket-template>

<issue-template>

## Parent

A reference to the parent issue on the tracker (if the source was an existing issue, otherwise omit this section).

## What to build

The end-to-end behaviour this ticket makes work, from the user's perspective, not layer-by-layer implementation.

**Architecture (recommended):** `.scratch/<feature-slug>/architecture/index.html`, ticket `T<NN>` (the ticket's number in the approved breakdown).

## Scenarios

```gherkin
Feature: <ticket title>

  Rule: <behaviour>

    Scenario: <happy path outcome>
      Given …
      When …
      Then …

    Scenario: <edge case outcome>
      …
```

## UX criteria

- `<Screen>_shows_<outcome>_when_<state>`

## Blocked by

- A reference to each blocking ticket, or "None (can start immediately)". Omit this section when blockers were set as native edges.

</issue-template>

In either form, avoid specific file paths or code snippets: they go stale fast. The Architecture pointer is the one path a ticket carries. Exception: if a prototype produced a snippet that encodes a decision more precisely than prose can (state machine, reducer, schema, type shape), inline it and note briefly that it came from a prototype. Trim to the decision-rich parts, not a working demo, just the important bits.
