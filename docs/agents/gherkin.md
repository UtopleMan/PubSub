# Gherkin Conventions

How this repo's Gherkin scenarios are written and run. Tickets carry scenarios as their acceptance criteria (`/pa-to-tickets`); `/pa-implement` and the `bdd` skill turn them into `.feature` files that go red, then green. `/pa-to-spec` fills in the seam and step vocabulary when seams are agreed.

## Seam

The public DI surface of a transport. A scenario builds a `ServiceCollection`, registers the transport (`AddPubSubInMemory(b => ...)` through `IPubSubBuilder`), builds the provider and resolves `IPublish<T>`, `IBatchPublish<T>` or `IFireAndForgetPublish<T>`. It observes through the transport's records (`Published<T>()`, `DeadLetters`) and through a recorder the test consumers write to.

Fakes at the edges: test contracts (`A`, `B`, `B1`, `B2`, `C`, `D`, one per publish mode, one with a routing key provider) and test consumers that record what they handled, their scope and the instance they received, and that can be scripted to publish, throw or take a scoped dependency.

Scenarios live in `tests/PubSub.InMemory.Specs` (Reqnroll on xUnit, Shouldly). Behaviour of the RabbitMQ transport is checked by xUnit transport contract tests, not scenarios.

## Step vocabulary

Every step a scenario may use, grouped by keyword. Reuse a step before adding one; a new step goes here first.

### Given: arrange state

- `a consumer of {contract}`
- `a consumer of {contract} that publishes {contracts}`
- `a consumer of {contract} that throws`
- `a consumer of {contract} that publishes {contract} then throws`
- `two consumers of {contract}`
- `a contract {contract} that can't be serialized`
- `a broadcast consumer of {contract}`
- `a broadcast consumer of {contract} that throws`
- `two broadcast registrations for {contract}`
- `two consumers of {contract} sharing one queue name`
- `a consumer with a scoped dependency`
- `a {mode} contract {contract} and a consumer of {contract}`
- `no registration for {contract}`

### When: act through the seam

- `{contract} is published`
- `{contract} is published through {interface}`
- `two messages are published`
- `a body of {contract} that can't be deserialized is published`
- `an {contract} whose routing key provider returns another key is published`
- `the {transport} transport and then the {transport} transport are added to one service collection`

### Then: observe through the seam

- `the consumer of {contract} has handled {contract} before PublishAsync returns`
- `the messages are handled in the order {list}`
- `each delivery saw a different instance of the scoped dependency`
- `the consumer received an equal message that is not the published instance`
- `{contract} is recorded as published`
- `no consumer runs`
- `the consumer of {contract} does not run`
- `{contract} is a dead letter with the consumer's type, queue and exception`
- `there are no dead letters`
- `each registration handles {contract} once`
- `only the first registered consumer handles {contract}`
- `registration throws`
- `PublishAsync completes`
- `PublishAsync throws`
- `resolving {interface} fails`

## Tags

A tag decides **where** a scenario runs. An untagged scenario runs everywhere, including the fast local lane.

| Tag | Meaning | Lane |
|---|---|---|
| `@requires-docker` | Needs infrastructure containers (database, broker…); the tag is what starts them | Excluded from the fast lane |
| `@wip` | Written, not yet expected to pass | Excluded everywhere until the tag is removed |

Add a row before using a new tag. Plain xUnit tests that need Docker live in `PubSub.RabbitMQ.IntegrationTests`, which as a whole is outside the fast lane.

## Glue

- Step definitions are grouped by topic, one binding class per topic, sharing state through a per-topic world object injected by constructor.
- Bindings are global: grep the existing step patterns and reuse a phrase before adding one.
