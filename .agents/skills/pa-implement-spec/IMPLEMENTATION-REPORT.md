# Implementation report

A self-contained HTML page showing a reviewer every production code path the spec changed: where it lives, and how a real caller reaches it. The diagrams carry the weight; prose is one line per item, in the domain's names from `GLOSSARY.md`.

## 1. Collect the changes

Take `git diff --name-status <merge-base>...<integration-branch>` and sort every file into one of three sets:

- **UI code**: everything related to UI. HTML/CSS/XAML and other UI driver code.
- **Test code**: everything under `src/Tests` (Unit, Specs, Shared), every `.feature` file, step bindings, test doubles and fixtures.
- **Production code**: everything else.

Test code appears in the report only as the **Tests and specs** list: never as a diff, snippet, diagram participant or code path.

UI code appears in the report only as the **User Interface** list: never as a diff, snippet, diagram participant or code path.

Among the test code, pick out the **changed screens**: every added or modified UX baseline under `src/Tests/Ux.<Platform>/` (the approved screenshot images, and the text baselines of a TUI). These are the only test files the report shows as content.

In production code, pick out the **schema changes**: every added or modified database migration, DDL script, or ORM model snapshot (EF Core's `*ModelSnapshot.cs`, for example). If there are none, skip step 4 and leave the Database section out of the report.

In production code, find each **changed symbol**: every added or modified method, function, endpoint, handler or component (`git diff -U0` gives the hunks; map each hunk to the symbol that encloses it).

## 2. Trace each changed symbol to its entry point

Walk the callers of each changed symbol upward until you reach an **entry point**: a UI action (page, component, controller action the UI calls), an HTTP or gRPC endpoint, a scheduled or background job, a message consumer, or a CLI command. Search by symbol name, and through interfaces and DI registrations to the implementations they resolve to. A symbol reachable from several entry points gets one trace per entry point.

Then group the traces by entry point: one **code path** per entry point, holding every changed symbol it reaches.

Changed production code that no entry point reaches (configuration, DI wiring, new types not yet called) goes under **Other changes**. Migrations go in the Database section instead.

Done when every changed symbol sits in at least one code path, under Other changes, or (for migrations) in the Database section.

## 3. Draw each code path as a draw.io sequence diagram

One diagram per code path: participants are the entry point and every class or module the call passes through, left to right in call order; messages are the method calls, top to bottom.

- Changed participants: amber fill (`fillColor=#fde68a`). Changed calls: red, thick (`strokeColor=#dc2626;strokeWidth=2`). Unchanged ones stay plain, so the eye lands on the change.
- Returns are dashed open arrows, drawn only when they carry data the reader needs.
- Each participant links to its source file with a VS Code link (below).

Write each diagram as a `.drawio` file next to the report, so it opens and edits in draw.io or the VS Code draw.io extension. The skeleton, with lifelines 200 apart (a lifeline's centre is `x + 70`) and messages 40 apart:

```xml
<mxfile>
  <diagram name="Place order">
    <mxGraphModel>
      <root>
        <mxCell id="0" />
        <mxCell id="1" parent="0" />
        <UserObject id="p1" label="CheckoutPage" link="vscode://file/ABS/PATH/CheckoutPage.razor:12">
          <mxCell style="shape=umlLifeline;perimeter=lifelinePerimeter;container=1;collapsible=0;recursiveResize=0;size=40;" vertex="1" parent="1">
            <mxGeometry x="0" y="0" width="140" height="320" as="geometry" />
          </mxCell>
        </UserObject>
        <UserObject id="p2" label="OrderService" link="vscode://file/ABS/PATH/OrderService.cs:30">
          <mxCell style="shape=umlLifeline;perimeter=lifelinePerimeter;container=1;collapsible=0;recursiveResize=0;size=40;fillColor=#fde68a;" vertex="1" parent="1">
            <mxGeometry x="200" y="0" width="140" height="320" as="geometry" />
          </mxCell>
        </UserObject>
        <mxCell id="m1" value="PlaceOrder(cart)" style="html=1;verticalAlign=bottom;endArrow=block;strokeColor=#dc2626;strokeWidth=2;" edge="1" parent="1">
          <mxGeometry relative="1" as="geometry">
            <mxPoint x="70" y="80" as="sourcePoint" />
            <mxPoint x="270" y="80" as="targetPoint" />
          </mxGeometry>
        </mxCell>
        <mxCell id="r1" value="OrderId" style="html=1;verticalAlign=bottom;endArrow=open;dashed=1;" edge="1" parent="1">
          <mxGeometry relative="1" as="geometry">
            <mxPoint x="270" y="120" as="sourcePoint" />
            <mxPoint x="70" y="120" as="targetPoint" />
          </mxGeometry>
        </mxCell>
      </root>
    </mxGraphModel>
  </diagram>
</mxfile>
```

## 4. Draw the schema changes as a draw.io ER diagram

One diagram for the whole spec. Work out the schema at the merge-base and at the integration branch tip (the ORM model snapshot at each commit is the most reliable source; otherwise read the migrations), and compare them table by table.

- Entities: every added, altered or dropped table, plus each table one foreign key away from them, so the reader sees what the change attaches to. Each entity lists its columns with type and `PK`/`FK` marks. A neighbouring table that didn't change shows only its key.
- Added tables and columns: amber fill (`fillColor=#fde68a`). Altered columns (type, nullability, default, rename): amber, with the change in the label (`Status varchar(20) → varchar(40)`). Dropped tables and columns: red text, struck through (`fontColor=#dc2626;fontStyle=8`). New or changed relationships: red, thick (`strokeColor=#dc2626;strokeWidth=2`). Unchanged ones stay plain.
- Relationships are edges with crow's-foot ends matching the cardinality (`ERmandOne`, `ERzeroToOne`, `ERoneToMany`, `ERzeroToMany`).
- Each entity links to the migration that changes it with a VS Code link.

Write it as `schema.drawio` next to the report. The skeleton, with entities 260 apart and rows 26 high:

```xml
<mxfile>
  <diagram name="Schema changes">
    <mxGraphModel>
      <root>
        <mxCell id="0" />
        <mxCell id="1" parent="0" />
        <UserObject id="t1" label="Orders" link="vscode://file/ABS/PATH/Migrations/20261130_AddOrderStatus.cs:14">
          <mxCell style="swimlane;fontStyle=1;childLayout=stackLayout;horizontal=1;startSize=26;horizontalStack=0;resizeParent=1;collapsible=0;" vertex="1" parent="1">
            <mxGeometry x="0" y="0" width="200" height="104" as="geometry" />
          </mxCell>
        </UserObject>
        <mxCell id="t1c1" value="PK Id int" style="text;align=left;spacingLeft=4;" vertex="1" parent="t1">
          <mxGeometry y="26" width="200" height="26" as="geometry" />
        </mxCell>
        <mxCell id="t1c2" value="FK CustomerId int" style="text;align=left;spacingLeft=4;" vertex="1" parent="t1">
          <mxGeometry y="52" width="200" height="26" as="geometry" />
        </mxCell>
        <mxCell id="t1c3" value="Status varchar(20)" style="text;align=left;spacingLeft=4;fillColor=#fde68a;" vertex="1" parent="t1">
          <mxGeometry y="78" width="200" height="26" as="geometry" />
        </mxCell>
        <UserObject id="t2" label="Customers" link="vscode://file/ABS/PATH/Migrations/20260101_Initial.cs:20">
          <mxCell style="swimlane;fontStyle=1;childLayout=stackLayout;horizontal=1;startSize=26;horizontalStack=0;resizeParent=1;collapsible=0;" vertex="1" parent="1">
            <mxGeometry x="260" y="0" width="200" height="52" as="geometry" />
          </mxCell>
        </UserObject>
        <mxCell id="t2c1" value="PK Id int" style="text;align=left;spacingLeft=4;" vertex="1" parent="t2">
          <mxGeometry y="26" width="200" height="26" as="geometry" />
        </mxCell>
        <mxCell id="e1" style="edgeStyle=entityRelationEdgeStyle;html=1;startArrow=ERzeroToMany;endArrow=ERmandOne;" edge="1" parent="1" source="t1c2" target="t2c1">
          <mxGeometry relative="1" as="geometry" />
        </mxCell>
      </root>
    </mxGraphModel>
  </diagram>
</mxfile>
```

## 5. Write the report

Write everything to a fresh folder in the OS temp directory (`$TMPDIR`, falling back to `/tmp`, or `%TEMP%` on Windows): `<tmpdir>/implementation-report-<timestamp>/index.html` plus the `.drawio` files (`schema.drawio` among them when the schema changed) and a `screens/` folder. Nothing lands in the repo.

Copy each changed screen's baseline into `screens/`. For a modified baseline, also write its previous version there with `git show <merge-base>:<path>`, so the page can show before and after.

Build `index.html` with a short script rather than by hand: it embeds each `.drawio` file's XML in the page, and the escaping is too easy to get wrong manually. The page loads only two scripts: Tailwind from `https://cdn.tailwindcss.com` and the draw.io viewer from `https://viewer.diagrams.net/js/viewer-static.min.js`. Each diagram is a viewer div whose `data-mxgraph` attribute is the HTML-escaped JSON `{"xml": "<the .drawio file's XML>", "toolbar": "zoom layers lightbox", "nav": true}`:

```html
<div class="mxgraph" data-mxgraph="{&quot;xml&quot;:&quot;&lt;mxfile&gt;...&quot;, ...}"></div>
```

**VS Code links** are `vscode://file/<absolute path>:<line>`, pointing into the main checkout with line numbers from the integration branch tip.

The page, top to bottom:

- **Header**: the spec's title linked to its issue, the integration branch, the merge-base commit, the date, and counts (code paths, changed symbols, tests, scenarios). One line under it: the links' line numbers match the integration branch, so check it out to follow them.
- **Changed screens**: one card per changed baseline, grouped by platform and titled with the UX criterion its test covers. A modified screen shows before and after side by side; a new one shows only after, marked new. Images are `<img>` tags pointing into `screens/`, at natural size up to the card's width and clickable to open full size; a text baseline shows in a monospace `<pre>`. Under each, a VS Code link to the test that captures it. Leave the section out when no baseline changed.
- **Code paths**: one card per entry point. The card's title names the behaviour in domain words ("Customer places an order"); under it the entry point, as a VS Code link. Then the sequence diagram. Then the changed symbols on that path, each a VS Code link to its first changed line (`OrderService.PlaceOrder`, monospace) with one line on what changed.
- **Database**: the ER diagram from `schema.drawio`, then the migrations in the order they apply, each a VS Code link with one line on what it does to the schema. Leave the section out when the schema didn't change.
- **Departures from the proposal**: one line per departure the implementers reported from the architecture proposal: the proposed element, what was built instead, the reason, and a VS Code link to the code as built. Leave the section out when there is no proposal or no departure.
- **Other changes**: the same symbol list for changed production code no entry point reaches, each with one line on why it changed.
- **Tests and specs**: added and changed test classes and methods, and `.feature` scenarios, grouped by project (Unit, Specs). Each is a VS Code link with its name and nothing more.
- **User Interface**: added and changed UI classes and methods, and HTML/CSS/XAML and other. Each is a VS Code link with its name and nothing more.

The page fills the full width of the browser: `w-full px-8` on the main container and no `max-w-*` anywhere, and each diagram div stretches to its card's width (`w-full`), so wide sequence diagrams need no horizontal scrolling. Style it like an editorial page, not a dashboard: `bg-stone-50`, generous whitespace, one accent colour, amber and red only for change as in the diagrams.

Done when every changed symbol, every added test and scenario, every changed baseline, and every added, altered or dropped table and column appears in the page, every image in `screens/` loads, every `.drawio` file parses as XML, and every link points at an existing file and line. Return the absolute path to `index.html`.
