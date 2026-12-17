Feature: Routing, a copy per consumer, competing consumers and broadcast

  Rule: Messages route by exchange and routing key

    Scenario: A message published under another routing key misses the consumer
      Given a consumer of A
      When an A whose routing key provider returns another key is published
      Then A is recorded as published
      And the consumer of A does not run

  Rule: Each consumer receives its own copy

    Scenario: Two consumers of a contract each handle it once
      Given two consumers of A
      When A is published
      Then each registration handles A once

  Rule: Consumers sharing a queue compete

    Scenario: Only the first registered consumer handles the message
      Given two consumers of A sharing one queue name
      When A is published
      Then only the first registered consumer handles A

  Rule: A broadcast subscription receives each message once

    Scenario: Broadcast reaches every registration once
      Given two broadcast registrations for A
      When A is published
      Then each registration handles A once

    Scenario: A throwing broadcast consumer drops the message
      Given a broadcast consumer of A that throws
      When A is published
      Then PublishAsync completes
      And there are no dead letters
