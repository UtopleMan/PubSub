---
name: csharp
description: C# coding standards and current language patterns (C# 15 / .NET 11). Use before writing, reviewing or editing .cs or .razor code, when wiring up services or dependency injection, when upgrading to net11.0, or on build errors CS8121, CS8509, CS8655, CS9370, CS9380 or CS9363.
---
# C# coding standards

Many rules in this skill have a good/bad example under the same heading in [EXAMPLES.md](EXAMPLES.md). Read the matching heading when the rule alone doesn't tell you what the code should look like.

## Language version

Write the latest language (C# 15, .NET 11) unless the project must stay backward compatible.

1. **Confirm the version.** `net11.0` without a `LangVersion` gives C# 15. To see the active version, add `#error version` temporarily: CS8304 reports the compiler and language versions.
2. **Raise the TFM, not the `LangVersion`.** A language version newer than the TFM's default is unsupported, and `latest` resolves differently per machine. Pin `15` or `preview` explicitly when you must set it.
3. **Unions on older TFMs** need `System.Runtime.CompilerServices.UnionAttribute` and `IUnion` referenced or defined in the project. They ship in the .NET 11 runtime, and the compiler does not synthesize them.
4. **Upgrading existing code:** read [BREAKING-CHANGES.md](BREAKING-CHANGES.md). `with(`, `union`, `closed` and (preview) `safe` became contextual keywords, so identifiers spelled like them need `@`.
5. When a feature spec and the Microsoft Learn language reference disagree, follow the Learn reference: it describes the shipped compiler.

## Naming

- **Name the positive case.** Negated booleans compound badly: `isNotDisabled` becomes `!isNotDisabled` at the call site.
- **Booleans** take an `is` / `has` / `can` / `should` prefix: `isExpired`, not `flag`, `status` or `check`.
- **Constants** are PascalCase: `MaxRetryCount`, not `MAX_RETRY_COUNT`.
- **Collections** are plural: `users`, `orderIds`, not `userList`, `userArray`.
- Avoid abbreviations except genuinely universal ones (`id`, `url`, `http`, `db`).
- **Pascal Casing**: types, public members and namespaces.
- **Camel Casing**: locals, parameters and private fields. Underscore prefixes (`_field`) are strictly prohibited, on backing fields too.
- **Interface Naming**: `I` prefix.
- **Type Parameter Naming**: `T` prefix and a meaningful name (`TEntity`).
- **Async Methods**: named for what they do, with no `Async` suffix: `Refresh`, not `RefreshAsync`. The `Task` return type and the `await` at the call site already say it is asynchronous. Framework and library methods keep their own names (`WaitAsync`).

## Functions

- **Small.** Aim for under 30 lines. Past that, a function is usually doing several things and wants splitting. This is a smell detector, not a hard limit — a 40-line function that is one flat switch statement is fine.
- **Two levels of nesting maximum. Return early.** Use guard clauses to put the exceptional cases where they're easy to scan and leave the main logic unindented, which is where a reader's eye goes first. A function with one exit point and six levels of nesting is worse than one with six exits and no nesting. To leave an outer loop, use a labeled `break`/`continue` ([LABELED-JUMPS.md](LABELED-JUMPS.md)).

## Comments

- **A comment says why, when the code can't:** a constraint from outside the code, a platform quirk or bug being worked around, a consequence of calling it wrong, or why the obvious approach was rejected. If a reader can work out the why from the code, leave the comment out.
- The same test applies to `///` XML docs: a summary earns its place with the why, not by restating the signature.
- A comment sits on its own line, starts with `// `, and has one blank line before it.

## Error Handling

Handle errors where you can do something useful about them. Passing an error up to a caller that has more context is correct; swallowing it is not.

- Never catch-and-ignore. An empty catch block hides the failure that would have told you what went wrong.
- Catch specific exception types rather than `System.Exception`, so genuinely unexpected failures still surface.
- A business outcome the caller is expected to handle is a **union** of result records: `union PlaceOrderResult(Placed, Rejected);`. The caller's exhaustive `switch` breaks at compile time when a new outcome is added.
- Throw for the exceptional: fail fast on programmer error (bad arguments, impossible states), and recover from environmental error (network, disk, third-party).
- Use `using` declarations instead of try-finally for disposal.

## Dependency Injection

Every application composes its object graph with `Microsoft.Extensions.DependencyInjection`, NativeAOT projects included: the container is trimming- and AOT-safe, so AOT is never a reason to hand-wire.

- **One composition root.** Register everything in `Program.cs` (or one `AddXxx(this IServiceCollection)` extension per feature, called from it) and resolve the root service once. Use `Host.CreateApplicationBuilder(args)` for console and worker apps, `WebApplication.CreateSlimBuilder(args)` for AOT web apps, or a bare `ServiceCollection` for a tool with no host.
- **Constructor injection through primary constructors.** A class names its dependencies as primary-constructor parameters and never constructs, or looks up, a service itself. `IServiceProvider` appears only in the composition root and in factories registered there.
- **Services are instances.** Anything with I/O, state, configuration or a clock is a registered service behind an interface; `static` is for pure functions.
- **Validate the graph at startup:** `ValidateOnBuild = true` and `ValidateScopes = true` (the host builders set both in Development).
- **Tests** construct the class under test directly with fakes, or build the same registrations with overrides.

Under NativeAOT, register so the trimmer can see every constructor:

- Use the generic overloads (`AddSingleton<IClock, SystemClock>()`) or a factory lambda. Their type parameters carry `[DynamicallyAccessedMembers(PublicConstructors)]`; a `Type` computed at run time does not.
- Register explicitly, without assembly scanning (Scrutor, reflection over `GetTypes()`).
- Register closed generic types. An open generic closed over a value type throws at resolve time under NativeAOT.
- Bind options with `AddOptions<T>().Bind(section)`; the configuration-binding source generator makes it AOT-safe and is on by default with `PublishAot`.
- Treat every IL2xxx/IL3xxx trim or AOT warning as a build error: each one is a constructor the published app may not find.

## Structure

Keep files focused. A file owns one concern: one primary thing plus its close helpers is easy to navigate; a 900-line grab-bag is not.

Order within a file: public API first, private helpers below. The reader looking for the entry point finds it immediately.

## DRY, but honestly

Extract logic that is duplicated *and* will change together. Two blocks that happen to look alike right now but serve different callers are not duplication — merging them creates a coupling you'll have to tear apart later.

Rule of thumb: duplicate once, extract on the third occurrence. By then you can see what actually varies.

## Patterns We Use
- Records for DTOs and commands
- Unions or `closed` hierarchies for "one of a fixed set" values
- Always pass CancellationToken to async methods

## Patterns We DON'T Use (Never Suggest)
- AutoMapper (write explicit mappings)
- Stored procedures
- Marker interfaces or OneOf-style wrappers (declare a `union`)

## Language Features

Reach for the newest form of each pattern:

- **Primary Constructors**: declare parameters on the class or struct and use them throughout, including for DI, instead of explicit fields.
- **Collection Expressions**: `[..a, ..b]` bracket syntax and spread over `new` and concatenation; `[with(capacity: n), ..src]` or `[with(comparer), a, b]` when the constructor needs arguments ([COLLECTION-ARGUMENTS.md](COLLECTION-ARGUMENTS.md)).
- **Default Lambda Parameters**: give lambda parameters defaults where callers usually pass the same value.
- **Alias Any Type**: `using Point = (int x, int y);` for complex types.
- **Params Collections**: `params` takes `List<T>`, `Span<T>`, `IEnumerable<T>`; use `params ReadOnlySpan<T>` when memory matters.
- **Locking**: lock a `private readonly Lock` field kept typed as `Lock` everywhere (as `object` or via `Monitor` it falls back to `Monitor`); when the critical section awaits, use `SemaphoreSlim(1, 1)` with `WaitAsync` and release in `finally`.
- **Field-Backed Properties**: `field` replaces a hand-written backing field, partial properties included.
- **Partial Properties and Indexers**: split a property's declaration from its implementation.
- **Implicit Index Access**: `^` works in object initializers.
- **Ref Struct Enhancements**: `ref struct` types can implement interfaces and be generic arguments under `allows ref struct`.
- **Extension Members**: `extension(...)` blocks add properties, methods and indexers without touching the original type.
- **Null-Conditional Assignment**: `customer?.Order = order;` over an `if (customer is not null)` block.
- **Implicit Span Conversions**: `Span<T>` and `ReadOnlySpan<T>` in performance-critical code, relying on implicit array-to-span conversion.

### C# 15 features

Read a feature's file before you write or review code that uses it.

| Feature | Syntax | Reach for it when | Reference |
| --- | --- | --- | --- |
| Collection expression arguments | `[with(args), e1, e2]` | A capacity, comparer or constructor argument matters | [COLLECTION-ARGUMENTS.md](COLLECTION-ARGUMENTS.md) |
| Union types | `union U(A, B);`, `[Union]` | A value is one of a fixed set of types | [UNIONS.md](UNIONS.md) |
| Closed hierarchies | `closed class`, `closed record class` | A value is one of your own subclasses | [CLOSED-HIERARCHIES.md](CLOSED-HIERARCHIES.md) |
| Extension indexers | `this[...]` in `extension(T x) { }` | Indexing, `^`, ranges or list patterns on a type you don't own | [EXTENSION-INDEXERS.md](EXTENSION-INDEXERS.md) |
| Labeled `break` / `continue` | `rows: for (...) { ... break rows; }` | Leaving or continuing an outer loop: replaces `goto` and found-flags | [LABELED-JUMPS.md](LABELED-JUMPS.md) |
| Static interface members down-level | `static` helpers in interfaces | Multi-targeting .NET Framework or `netstandard2.0` | [below](#static-interface-members-on-older-runtimes) |
| Memory safety model (**preview**) | `unsafe(expr)`, `safe`, requires-unsafe members | **Only when the user opts in** to the preview | [MEMORY-SAFETY.md](MEMORY-SAFETY.md) |

### Union or closed hierarchy?

| Choose a `union` when | Choose a `closed` hierarchy when |
| --- | --- |
| The cases are existing or unrelated types (`int`, `string`, third-party types) | You own every case type and they form one family |
| The cases share nothing: no base, no shared members | The cases share base members, state or virtual behavior |
| A lightweight struct wrapper suits you (value-type cases box) | You want reference semantics and polymorphism |
| One type may belong to several unions | A type belongs to exactly one family |

### Exhaustive switches

Both features exist to make a `switch` *expression* exhaustive with no default arm. The same rules hold for both:

- Switch on the union value or the closed base itself (`u switch`, `this switch`), never on `.Value` or `object`.
- Close the switch with a `null` arm instead of `_`. A `null` arm keeps CS8509 firing when someone adds a case. A `_` arm swallows the new case silently.
- Handle `null` whenever the input is nullable or can be a `default` union. A `default` union holds null contents that the compiler doesn't warn about (see [UNIONS.md](UNIONS.md#null-and-default)).

### Static interface members on older runtimes

C# 15 lets you declare and call **non-virtual static** interface members even on runtimes without default interface methods (.NET Framework, `netstandard2.0`). Call them through the interface: `IMeasurement.ToMeters(250)`.

Instance default implementations, `static abstract`/`static virtual` members, and `protected`/`protected internal`/`private protected` interface members still need runtime support. For down-level targets, keep interface helpers static and non-virtual, with none of the `protected` access modifiers.

## Code Layout

- **Indentation**: 4 spaces, no tabs.
- **Curly Braces**: Allman style, and braces on every block, including single-statement bodies.
- **Line Statements**: one statement and one declaration per line; one blank line between method and property definitions.
- **Namespaces**: file-scoped.
- **Using Directives**: rely on `ImplicitUsings`; project-wide extras go in one `GlobalUsings.cs`; the rest sit outside the namespace, sorted alphabetically.

## Types and Variables

- **Type Specification**: language keywords (`string`, `int`), not runtime types (`System.String`).
- **Type Inference (var)**: `var` only when the type is obvious from the assigned value, and in LINQ query declarations; built-in types spelled out.
- **Null Checks**: `is null` / `is not null`.

## Strings

- **String Interpolation**: for short concatenation.
- **StringBuilder**: when appending lots of text in a loop.
- **Raw String Literals**: over escape sequences.

## Other

- **Object Initializers**: to set properties at creation.
- **LINQ**: filter with `Where` early.
- **Event Handlers**: lambdas for handlers that are never removed.
- **Parameter Modifiers**: lambdas take `out`/`ref` modifiers without explicit types.
- **Call Via Class Name**: call static members through the class name.

## Diagnostics

| Diagnostic | Meaning | Reference |
| --- | --- | --- |
| CS8121 | A type pattern matches no union case type (e.g. `pet is Pet`) | [UNIONS.md](UNIONS.md) |
| CS8509 | Switch not exhaustive: a missing union case or an inaccessible closed subtype | [UNIONS.md](UNIONS.md), [CLOSED-HIERARCHIES.md](CLOSED-HIERARCHIES.md) |
| CS8655 | Union contents are maybe-null and there is no `null` arm | [UNIONS.md](UNIONS.md) |
| CS8510 | Unreachable arm: a base arm before its subtype, or after all subtypes | [CLOSED-HIERARCHIES.md](CLOSED-HIERARCHIES.md) |
| CS0121 / CS0411 on `with(...)` | `with` arguments don't pick overloads or infer type arguments | [COLLECTION-ARGUMENTS.md](COLLECTION-ARGUMENTS.md) |
| CS9370 / CS9380 / CS1519 | `union` / `closed` used as an identifier | [BREAKING-CHANGES.md](BREAKING-CHANGES.md) |
| CS9363, CS9376, CS9392, CS9401, CS0227 | Preview memory-safety rules | [MEMORY-SAFETY.md](MEMORY-SAFETY.md) |
| IL2xxx / IL3xxx | A trim or AOT warning, often an unseen constructor in a DI registration | [Dependency Injection](#dependency-injection) |
| `SwitchExpressionException` at run time | A `default` union reached a switch with no `null` arm | [UNIONS.md](UNIONS.md#null-and-default) |

The work is done when every construct you wrote or reviewed has been checked against the rule or feature file that covers it, and the build reports none of these diagnostics.

Sources: [What's new in C# 15](https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-15), [Roslyn language feature status](https://github.com/dotnet/roslyn/blob/main/docs/Language%20Feature%20Status.md), [DI and NativeAOT](https://learn.microsoft.com/dotnet/core/extensions/dependency-injection).
