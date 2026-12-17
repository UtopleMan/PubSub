# PubSub

A publish/subscribe messaging library: services publish message contracts and consumers receive them through a transport.

## Language

### Messages

**Contract**:
A message type that carries a topic, and a publish mode when it is published.
_Avoid_: Event, message class

**Cascade**:
A published message plus every message its consumers publish in turn, transitively.
_Avoid_: Chain, fan-out

### Receiving

**Consumer**:
A registered receiver of one contract.
_Avoid_: Handler, subscriber, listener

**Broadcast subscription**:
A subscription in which every process receives its own copy of each message; a message that fails there is dropped, not dead-lettered.
_Avoid_: Fan-out subscription

**Dead letter**:
A message a consumer failed to handle, set aside with the failure for inspection or replay.
_Avoid_: Poison message, failed message

**Error queue**:
Where dead letters for one consumer's queue sit on the broker.
_Avoid_: DLQ, dead-letter queue

### Infrastructure

**Transport**:
What carries messages from publishers to consumers: RabbitMQ in production, or in memory for tests.
_Avoid_: Bus, broker, backend
