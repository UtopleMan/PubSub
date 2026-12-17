---
name: pa-review
description: "Review the changes since a fixed point (commit, branch, tag, or merge-base) along three axes: Standards (does the code follow this repo's documented coding standards?), Spec (does the code match what the originating issue/spec asked for?) and UX (is every screen the change touches covered by a UX test whose baseline matches the spec?). Runs the reviews in parallel sub-agents and reports them side by side. Use when the user wants to review a branch, a PR, work-in-progress changes, or asks to \"review since X\"."
---

Three-axis review of the diff between `HEAD` and a fixed point the user supplies:

- **Standards**: does the code conform to this repo's documented coding standards?
- **Spec**: does the code faithfully implement the originating issue / spec?
- **UX**: is every screen the change touches covered by a UX test, and does every baseline match the spec?

The axes run as **parallel sub-agents** so they don't pollute each other's context, then this skill aggregates their findings.

The issue tracker should have been provided to you. If not, tell the user to run `/pa-setup`.

## Process

### 1. Pin the fixed point

Whatever the user said is the fixed point (a commit SHA, branch name, tag, `main`, `HEAD~5`, etc.). If they didn't specify one, ask for it.

Capture the diff command once: `git diff <fixed-point>...HEAD` (three-dot, so the comparison is against the merge-base). Also note the list of commits via `git log <fixed-point>..HEAD --oneline`.

Before going further, confirm the fixed point resolves (`git rev-parse <fixed-point>`) and the diff is non-empty. A bad ref or empty diff should fail here, not inside two parallel sub-agents.

### 2. Identify the spec source

Look for the originating spec, in this order:

1. Issue references in the commit messages (`#123`, `Closes #45`, GitLab `!67`, etc.), fetched via the workflow in the tracker doc.
2. A path the user passed as an argument.
3. A spec file under `docs/`, `specs/`, or `.scratch/` matching the branch name or feature.
4. If nothing is found, ask the user where the spec is. If they say there isn't one, the **Spec** sub-agent will skip and report "no spec available".

From the spec and its tickets, collect every **UX criterion** (a ticket's `## UX criteria` section) and the mockups or prototype screenshots the spec's Testing Decisions name: the UX sub-agent checks against them.

### 3. Identify the standards sources

Search the repo for every file that documents how code should be written. When `CODING_STANDARDS.md` or `CONTRIBUTING.md` exists, it must be on the list. When the diff touches UI code, the `pa-ui-coding` skill's rules are on it too.

On top of whatever the repo documents, the Standards axis always carries the **smell baseline** below: a fixed set of code smells, mostly Fowler's (_Refactoring_, ch.3), that applies even when a repo documents nothing. Two rules bind it:

- **The repo overrides.** A documented repo standard always wins; where it endorses something the baseline would flag, suppress the smell.
- **Always a judgement call.** Each smell is a labelled heuristic ("possible Feature Envy"), never a hard violation. Like any standard here, skip anything tooling already enforces.

Each smell reads *what it is* → *how to fix*; match it against the diff:

- **Mysterious Name**: a function, variable, or type whose name doesn't reveal what it does or holds. → rename it; if no honest name comes, the design's murky.
- **Duplicated Code**: the same logic shape appears in more than one hunk or file in the change. → extract the shared shape, call it from both.
- **Feature Envy**: a method that reaches into another object's data more than its own. → move the method onto the data it envies.
- **Data Clumps**: the same few fields or params keep travelling together (a type wanting to be born). → bundle them into one type, pass that.
- **Primitive Obsession**: a primitive or string standing in for a domain concept that deserves its own type. → give the concept its own small type.
- **Repeated Switches**: the same `switch`/`if`-cascade on the same type recurs across the change. → replace with polymorphism, or one map both sites share.
- **Shotgun Surgery**: one logical change forces scattered edits across many files in the diff. → gather what changes together into one module.
- **Divergent Change**: one file or module is edited for several unrelated reasons. → split so each module changes for one reason.
- **Speculative Generality**: abstraction, parameters, or hooks added for needs the spec doesn't have. → delete it; inline back until a real need shows.
- **Message Chains**: long `a.b().c().d()` navigation the caller shouldn't depend on. → hide the walk behind one method on the first object.
- **Middle Man**: a class or function that mostly just delegates onward. → cut it, call the real target direct.
- **Refused Bequest**: a subclass or implementer that ignores or overrides most of what it inherits. → drop the inheritance, use composition.
- **Comments**: a comment that narrates what the code does (the how) instead of why it does it, or that marks no edge case, constraint or workaround. → delete it;
- **High CRAP Score**: a changed method scoring 6 or over in the CRAP scores from step 4: too many decisions for the tests that cover it. → split it into smaller methods, each making one decision.

### 4. Score the changed methods

The **CRAP score** combines a method's cyclomatic complexity with how much of it the tests cover: complexity² × (1 − coverage)³ + complexity. Score every C# method the diff adds or changes, except UI-layer code (Razor components and pages, XAML and its code-behind, views, controls, and other code that draws the screen) and test code. UI-layer code is the UX axis's to cover instead.

1. Run the test suite once with coverage into a fresh folder, `<coverage-dir>`, so no earlier run's reports mix in. The command depends on the test runner that `global.json` names:
   - **VSTest** (no `"test": { "runner": … }` in `global.json`): `dotnet test --collect:"XPlat Code Coverage" --results-directory <coverage-dir>`. The test projects need `coverlet.collector`.
   - **Microsoft.Testing.Platform** (`"runner": "Microsoft.Testing.Platform"`): `dotnet test --coverage --coverage-output-format cobertura --results-directory <coverage-dir>`. Each test project needs a `Microsoft.Testing.Extensions.CodeCoverage` package reference; without it `dotnet test` exits 5 with "Handshake failures". `--collect` is VSTest-only and fails here the same way.

   Either way you get one Cobertura report per test project, and `crap.cs` merges them all.
2. From the diff's hunks, list each changed method as `Type.Method` with its file.
3. For each, run `crap.cs` from this skill's folder: `dotnet run <skill-folder>/crap.cs -- <file> <Type.Method> --coverage <coverage-dir> --threshold 6`. It prints the complexity, the coverage and the score, and marks scores over 6 as `OVER 6`.

Done when every changed non-UI method has a score and those scoring 6 or over are collected as one table (method, file:line, complexity, coverage, CRAP). Leave methods under 6 out of the table and the report. When none score 6 or over, pass "no methods with a CRAP score of 6 or over" on instead. When the suite or the tool can't run, record why and pass "no CRAP scores" on instead.

### 5. Spawn the sub-agents in parallel

Issue the sub-agent calls together, in the foreground, and aggregate the reports they return.

**Standards sub-agent prompt** should include:

- The full diff command and commit list.
- The list of standards-source files you found in step 3, **plus the smell baseline from step 3** pasted in full (the sub-agent has no other access to it).
- The CRAP score table from step 4.
- The brief: "Report, per file/hunk where relevant, (a) every place the diff violates a documented standard: cite the standard (file + the rule); and (b) any baseline smell you spot: name it and quote the hunk. Distinguish hard violations from judgement calls: documented-standard breaches can be hard, but baseline smells are always judgement calls, and a documented repo standard overrides the baseline. Skip anything tooling enforces. Under 400 words."

**Spec sub-agent prompt** should include:

- The diff command and commit list.
- The path or fetched contents of the spec.
- The brief: "Report: (a) requirements the spec asked for that are missing or partial; (b) behaviour in the diff that wasn't asked for (scope creep); (c) requirements that look implemented but where the implementation looks wrong. Quote the spec line for each finding. Under 400 words."

**UX sub-agent prompt** should include:

- The diff command and commit list.
- The UX criteria and the mockups or prototype screenshots from step 2, and a pointer to `docs/agents/ux.md`.
- The brief: "Call the Skill tool with \"pa-ux-test\" first. Report: (a) **uncovered**: a UX criterion with no UX test, and a UI-layer file the diff changes that no UX test reaches; (b) **looks wrong**: open every baseline image the diff adds or changes (the Read tool displays images) and check it against its criterion, the spec and any mockup, point by point; a changed baseline whose criterion didn't change is a regression to explain; (c) **test smells**: pa-ux-test's anti-patterns, a test that sets up the stub other than through the UX seam, and any route from the release build to the stub. Quote the criterion or spec line for each finding, and list the baselines you inspected. Under 400 words."

If the spec is missing, skip the Spec sub-agent and note this in the final report. If the diff touches no UI-layer code and changes no baseline, skip the UX sub-agent and note "no UI in this change".

### 6. Aggregate

Present the reports under `## Standards`, `## Spec` and `## UX` headings, verbatim or lightly cleaned. Do **not** merge or rerank findings, because the axes are deliberately separate (see _Why separate axes_).

End with a one-line summary: total findings per axis, and the worst issue _within each axis_ (if any). Don't pick a single winner across axes: that's the reranking the separation exists to prevent.

## Why separate axes

A change can pass one axis and fail another:

- Code that follows every standard but implements the wrong thing → **Standards pass, Spec fail.**
- Code that does exactly what the issue asked but breaks the project's conventions → **Spec pass, Standards fail.**
- Behaviour that is right and code to standard, but a screen that is uncovered or draws wrong → **Standards and Spec pass, UX fail.**

Reporting them separately stops one axis from masking another.
