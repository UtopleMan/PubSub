# Architecture proposal

A self-contained HTML page proposing how the approved tickets change the system's architecture, for the user to review before the tickets are published. The diagrams carry the weight; prose is one line per item, in the domain's names from `GLOSSARY.md`.

The proposal is a **recommendation**: implementers follow it unless they find a better route. Propose the simplest design that delivers every ticket's scenarios and UX criteria, respecting the ADRs in the areas it touches.

## 1. Read the inputs

Read the approved tickets (the breakdown from the conversation, numbered as in the example map), `GLOSSARY.md` or `CONTEXT.md`, the ADRs, and `docs/agents/gherkin.md` and `docs/agents/ux.md` where they exist. Every element in the proposal is **tagged** with the ticket(s) that add, change or remove it: `T01`, `T02`, … from the breakdown's numbering.

## 2. Map the system as it is

Explore the codebase and list its **components**, reading the layout the repo actually has:

- **Aggregate roots**: one component per aggregate root, whatever projects or folders make it up. Where a root has its own Contracts project, that is its **provided interface**; its other projects (Services, Models, …) are nested parts.
- **Everything else** that builds or runs on its own: server hosts, shared code, client apps and client libraries.

Edges between components are project references to a provided interface, and runtime calls across the wire (HTTP, gRPC, messages).

Done when every project or package in the solution belongs to exactly one component.

## 3. Design the change

Work out, ticket by ticket, what the tickets need:

- **Components** added, removed, or gaining or losing an edge.
- **Schema**: tables and columns added, altered or dropped, against the current schema (the ORM model snapshot is the most reliable source; otherwise the migrations).
- **Classes** added, removed or changed. A changed class is one gaining, losing or changing a public member. Give each one a one-line **responsibility**.
- **Interactions**: every new or changed flow that crosses a component boundary, from the entry point that starts it (a UI action, endpoint, job, message consumer or CLI command).
- **Design decisions**: every choice another architect could reasonably make differently (a new aggregate root vs. extending one, sync vs. async, where a seam goes). For each, the choice, the alternative rejected, and the reason.

Done when every ticket scenario and UX criterion is served by some element of the design, and every element carries its ticket tags.

## 4. Draw the diagrams

Draw each diagram as a `.drawio` file. Colour coding, as in the implementation report: added and changed elements amber (`fillColor=#fde68a`), removed ones red and struck through (`fontColor=#dc2626;fontStyle=8`), new or changed edges red and thick (`strokeColor=#dc2626;strokeWidth=2`). Unchanged elements stay plain, so the eye lands on the change. Every label ends with its ticket tags in brackets (`OrderService [T01, T03]`); unchanged elements carry none. Each existing element links to its source with a VS Code link (`vscode://file/<absolute path>:<line>`, into the current checkout).

- **`components.drawio`**: one UML component diagram of the whole system: every component, changed or not. A component with nested parts is a container holding them; its provided interface is a lollipop on its edge; a dependency is a dashed open arrow from the requiring component to the lollipop. Skeleton below.
- **`classes-<component>.drawio`**: one UML class diagram per component the tickets change. It shows the added, removed and changed classes (a changed class lists only its added, removed or changed members), with the interfaces they implement and the types they hold drawn plain for context. Each class's responsibility is the first row under its name, in italics. Skeleton below.
- **`schema.drawio`**: the ER diagram of the proposed schema change, drawn to step 4 of `pa-implement-spec`'s `IMPLEMENTATION-REPORT.md` (read it), with entities linking to their ORM model class where one exists. Leave it out when the schema doesn't change.
- **`interaction-<NN>.drawio`**: one UML sequence diagram per new or changed cross-component interaction, drawn to step 3 of `pa-implement-spec`'s `IMPLEMENTATION-REPORT.md` (read it). Lifelines are the classes at the component boundaries (endpoint, contract interface, client, consumer), each labelled `<Class> (<Component>)`, starting at the entry point.

The component skeleton (an aggregate root with a nested part and its Contracts as a lollipop, required by a host):

```xml
<mxfile>
  <diagram name="Components">
    <mxGraphModel>
      <root>
        <mxCell id="0" />
        <mxCell id="1" parent="0" />
        <UserObject id="c1" label="Orders [T01]" link="vscode://file/ABS/PATH/Orders">
          <mxCell style="shape=component;align=left;spacingLeft=36;verticalAlign=top;container=1;collapsible=0;fillColor=#fde68a;" vertex="1" parent="1">
            <mxGeometry x="0" y="0" width="220" height="120" as="geometry" />
          </mxCell>
        </UserObject>
        <mxCell id="c1p1" value="Orders.Services [T01]" style="shape=component;align=left;spacingLeft=36;fillColor=#fde68a;" vertex="1" parent="c1">
          <mxGeometry x="20" y="40" width="180" height="50" as="geometry" />
        </mxCell>
        <mxCell id="i1" value="Orders.Contracts" style="ellipse;html=1;verticalLabelPosition=bottom;verticalAlign=top;" vertex="1" parent="1">
          <mxGeometry x="290" y="50" width="20" height="20" as="geometry" />
        </mxCell>
        <mxCell id="i1e" style="endArrow=none;html=1;" edge="1" parent="1" source="c1" target="i1">
          <mxGeometry relative="1" as="geometry" />
        </mxCell>
        <UserObject id="c2" label="Api" link="vscode://file/ABS/PATH/Api">
          <mxCell style="shape=component;align=left;spacingLeft=36;" vertex="1" parent="1">
            <mxGeometry x="420" y="35" width="180" height="50" as="geometry" />
          </mxCell>
        </UserObject>
        <mxCell id="d1" style="endArrow=open;dashed=1;html=1;strokeColor=#dc2626;strokeWidth=2;" edge="1" parent="1" source="c2" target="i1">
          <mxGeometry relative="1" as="geometry" />
        </mxCell>
      </root>
    </mxGraphModel>
  </diagram>
</mxfile>
```

The class skeleton (a new class with its responsibility, one member, and the interface it implements), with rows 26 high:

```xml
<mxfile>
  <diagram name="Orders classes">
    <mxGraphModel>
      <root>
        <mxCell id="0" />
        <mxCell id="1" parent="0" />
        <mxCell id="k1" value="OrderService [T01]" style="swimlane;fontStyle=1;childLayout=stackLayout;horizontal=1;startSize=26;horizontalStack=0;resizeParent=1;collapsible=0;fillColor=#fde68a;" vertex="1" parent="1">
          <mxGeometry x="0" y="0" width="260" height="86" as="geometry" />
        </mxCell>
        <mxCell id="k1r" value="Places orders and enforces stock limits" style="text;align=left;spacingLeft=4;fontStyle=2;" vertex="1" parent="k1">
          <mxGeometry y="26" width="260" height="26" as="geometry" />
        </mxCell>
        <mxCell id="k1s" style="line;strokeWidth=1;" vertex="1" parent="k1">
          <mxGeometry y="52" width="260" height="8" as="geometry" />
        </mxCell>
        <mxCell id="k1m1" value="+ PlaceOrder(cart): OrderId" style="text;align=left;spacingLeft=4;" vertex="1" parent="k1">
          <mxGeometry y="60" width="260" height="26" as="geometry" />
        </mxCell>
        <UserObject id="k2" label="«interface» IOrderService" link="vscode://file/ABS/PATH/IOrderService.cs:5">
          <mxCell style="swimlane;fontStyle=1;childLayout=stackLayout;horizontal=1;startSize=26;horizontalStack=0;resizeParent=1;collapsible=0;" vertex="1" parent="1">
            <mxGeometry x="0" y="-140" width="260" height="26" as="geometry" />
          </mxCell>
        </UserObject>
        <mxCell id="g1" style="endArrow=block;endFill=0;dashed=1;html=1;strokeColor=#dc2626;strokeWidth=2;" edge="1" parent="1" source="k1" target="k2">
          <mxGeometry relative="1" as="geometry" />
        </mxCell>
      </root>
    </mxGraphModel>
  </diagram>
</mxfile>
```

## 5. Write the report

Write everything to `.scratch/<feature-slug>/architecture/` in the repo: `index.html` beside the `.drawio` files. Replace any earlier version in that folder on each revision.

Build `index.html` with a short script, as step 5 of `pa-implement-spec`'s `IMPLEMENTATION-REPORT.md` builds its page: the same two scripts (Tailwind and the draw.io viewer), each diagram embedded as a `mxgraph` viewer div, and the same full-width editorial styling.

The page, top to bottom:

- **Header**: the feature's title, the spec it came from, the date, the commit the proposal was made against, and counts (components changed, classes added, changed and removed, tables changed, interactions). One line under it: this is a recommendation, and implementers may take a better route.
- **Design decisions**: one card per decision: the choice, the rejected alternative, the reason, and its ticket tags. First, because it is what the reviewer most likely pushes back on.
- **Components**: the component diagram, then each added, changed or removed component with one line on why, and its ticket tags.
- **Database**: the ER diagram, then each table change with one line on what it does and its ticket tags. Leave the section out when the schema doesn't change.
- **Classes**: one card per component, holding its class diagram, then each added, changed or removed class with its responsibility and ticket tags.
- **Interactions**: one card per interaction. Its title names the behaviour in domain words ("Customer places an order"), with its entry point, then the sequence diagram and its ticket tags.
- **By ticket**: one row per ticket, with its title and every element tagged with it, each linking to its card above.

Done when every ticket appears in By ticket with at least one element (or `No architectural change`), every element carries its ticket tags, every `.drawio` file parses as XML, and every link points at an existing file and line. Return the absolute path to `index.html`.
