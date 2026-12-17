Feature: One message reaches one consumer in memory

  Rule: Publishing runs to completion

    Scenario: A consumer has handled the message before PublishAsync returns
      Given a consumer of A
      When A is published
      Then the consumer of A has handled A before PublishAsync returns

  Rule: Every publish is recorded

    Scenario: A message with no consumer is recorded and not delivered
      Given no registration for A
      When A is published
      Then A is recorded as published
      And no consumer runs

  Rule: Each delivery gets its own copy

    Scenario: A consumer receives a copy, not the published instance
      Given a consumer of A
      When A is published
      Then the consumer received an equal message that is not the published instance

    Scenario: A contract that can't be serialized fails the publish
      Given a contract X that can't be serialized
      When X is published
      Then PublishAsync throws

  Rule: Each delivery gets its own scope

    Scenario: Two deliveries resolve two scopes
      Given a consumer with a scoped dependency
      When two messages are published
      Then each delivery saw a different instance of the scoped dependency
