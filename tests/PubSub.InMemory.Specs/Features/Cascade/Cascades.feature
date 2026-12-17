Feature: Cascades run to completion, breadth-first

  Rule: Publishing returns after the whole cascade is handled

    Scenario: A message published by a consumer is handled before PublishAsync returns
      Given a consumer of A that publishes B
      And a consumer of B
      When A is published
      Then the consumer of B has handled B before PublishAsync returns

  Rule: Messages are handled in the order they were published

    Scenario: B1 is handled before B2
      Given a consumer of A that publishes B1, B2
      And a consumer of B1
      And a consumer of B2
      When A is published
      Then the messages are handled in the order A, B1, B2

  Rule: A cascade is handled breadth-first

    Scenario: A consumer finishes before the messages it published are handled
      Given a consumer of A that publishes B, C
      And a consumer of B that publishes D
      And a consumer of C
      And a consumer of D
      When A is published
      Then the messages are handled in the order A, B, C, D
