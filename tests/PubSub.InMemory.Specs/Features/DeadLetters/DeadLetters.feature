Feature: Dead letters

  Rule: A failing consumer dead-letters, and the publisher does not see the exception

    Scenario: A throwing consumer dead-letters the message
      Given a consumer of A that throws
      When A is published
      Then PublishAsync completes
      And A is a dead letter with the consumer's type, queue and exception

    Scenario: A body that can't be deserialized dead-letters
      Given a consumer of A
      When a body of A that can't be deserialized is published
      Then PublishAsync completes
      And A is a dead letter with the consumer's type, queue and exception

  Rule: A failure doesn't stop the cascade

    Scenario: A message published before the consumer threw is still handled
      Given a consumer of A that publishes B then throws
      And a consumer of B
      When A is published
      Then the consumer of B has handled B before PublishAsync returns
      And A is a dead letter with the consumer's type, queue and exception
