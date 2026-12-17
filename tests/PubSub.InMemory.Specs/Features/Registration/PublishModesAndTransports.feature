Feature: Publish modes, lifetime and one transport per collection

  Rule: Every publish mode runs to completion

    Scenario Outline: A <mode> contract is handled before PublishAsync returns
      Given a <mode> contract A and a consumer of A
      When A is published through <interface>
      Then the consumer of A has handled A before PublishAsync returns

      Examples:
        | mode              | interface                |
        | ConfirmPerMessage | IPublish<A>              |
        | Batched           | IBatchPublish<A>         |
        | FireAndForget     | IFireAndForgetPublish<A> |

  Rule: Only the contract's publish mode is registered

    Scenario: Resolving another mode's publisher fails
      Given a Batched contract A and a consumer of A
      Then resolving IPublish<A> fails

  Rule: One service collection, one transport

    Scenario Outline: Registering a second transport throws
      When the <first> transport and then the <second> transport are added to one service collection
      Then registration throws

      Examples:
        | first     | second    |
        | in-memory | RabbitMQ  |
        | RabbitMQ  | in-memory |
