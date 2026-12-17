---
name: pa-implement
description: "Implement a ticket or spec behaviour-first: its Gherkin scenarios and UX criteria go red, then green, via the bdd, pa-tdd and pa-ux-test skills."
disable-model-invocation: true
---

Implement the work described by the user in the spec or tickets.

If the user passes a ticket reference, fetch it from the issue tracker and state its title before starting. If the reference is ambiguous, ask. Note the `HEAD` commit before changing anything: it is the base the implementation report diffs against.

Call the Skill tool with "bdd" (it calls "pa-tdd" for the inner loop). The ticket's scenarios are the confirmed example map, so start at bdd's step 2. The seam is the one the parent spec agreed and `docs/agents/gherkin.md` records; pa-tdd's pre-agreed-seam rule is met by it. If the work has no scenarios yet, run bdd's example mapping with the user first.

If the ticket has UX criteria, also call the Skill tool with "pa-ux-test": its UX criteria are the confirmed list, so start at pa-ux-test's step 2, at the UX seam `docs/agents/ux.md` records. If the ticket changes what the user sees but carries no UX criteria, list them with the user first, as pa-ux-test's step 1.

Each ticket scenario becomes a `.feature` scenario, verbatim apart from glue-driven step rewording. Each goes **red** on a `Then` before it goes **green**.

Run typechecking regularly, single feature files regularly, and the full test suite once at the end. Scenarios tagged to run elsewhere (see `docs/agents/gherkin.md`) are excluded from the local run; report them as not run.

Done when every ticket scenario has a matching green `.feature` scenario, every UX criterion has a green UX test whose baseline you inspected against the ticket (naming the points you checked), and the full suite is green.

Then call the Skill tool with "pa-review" to review the work. Fix every issue it raises, measuring each changed method's CRAP score with `crap.cs` from `pa-review`'s skill folder, as `pa-review`'s step 4 runs it. Then call the Skill tool with "pa-review" again. Done when every finding the first review raised is gone or marked won't-fix, and every changed method scores under 6 with `crap.cs`; until then, fix what remains and review again.

Run a **report subagent** in the foreground to write the **implementation report**: an HTML page of every production code path the ticket changed, each traced as a sequence diagram from the entry point that starts it (UI, job or service) down to the changed code, with screenshots of every changed UI screen and an ER diagram of any database schema change, built from [IMPLEMENTATION-REPORT.md](IMPLEMENTATION-REPORT.md). Point it at the ticket and the commit the work started from, and tell it to read that file first. Open the report it returns and give the user its absolute path.

Don't commit your work to the current branch. 
