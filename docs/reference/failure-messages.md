# Failure messages

Every failure is a `HarnessAssertionException` whose message starts with the step that failed:

```
step 4 ThenAppended<WidgetRenamed>(3f0c…): no WidgetRenamed matching the predicate appended by step 3 When(RenameWidget).
Actual events:
  v2 WidgetRenamed {"Id":"3f0c…","Name":"Cog"}
```

When an exception caused the failure, it is the `InnerException`. Payloads are serialized with the store's own Marten serializer.

A `When` or `WhenQuery` step is labelled with its message type, such as `When(RenameWidget)`. If the factory threw or returned null there is no message, so the label is just `When` or `WhenQuery<TResponse>`.

## Infrastructure failures

These are test setup problems. They fail the scenario at the step where they happen, and `ThenThrows` can't claim them.

| When | Message (after the step) | `InnerException` |
|---|---|---|
| No handler is registered | `no Wolverine handler is registered for <Message>` | `IndeterminateRoutesException` |
| Tracking timed out | `Wolverine tracking timed out after <TrackingTimeout> (TrackingTimeout) waiting for <Command> and its cascaded messages` | `TimeoutException` |
| Query returned the wrong type | `expected the handler to return <TResponse>, but it returned <Actual>` | none |
| Projection sync failed or timed out | `projection sync (<mode>) failed with <type> (ProjectionTimeout <timeout>)`, or `projection sync (<mode>) of <TStore> failed with ...` for an ancillary store | the sync exception |
| A store isn't registered in the host (thrown at the `InStore` or `Setup` line, not as a step failure) | `<TStore> is not registered in the host. Register it with AddMartenStore<TStore>() before using it in a scenario.` | none (`InvalidOperationException`) |
| A Given's write failed | `writing the Given failed with <type>. If the stream already exists, use a fresh id per test.` | for example `ExistingStreamIdCollisionException` |
| A stream id is the wrong kind for the store (checked before any step runs) | `the stream id <id> is a string, but the store uses Guid stream ids (StreamIdentity.AsGuid). Pass a Guid, or a typed id that wraps a Guid.` (or the reverse) | none |
| A factory threw | `building the events/command/query threw <type>` | the factory's exception |
| A factory returned null | `the command/query factory returned null` | none |
| A predicate threw | `the predicate threw <type>` | the predicate's exception |
| `WhenHttp` on a host that isn't an Alba host | `WhenHttp needs an Alba host (IAlbaHost), but Setup was given <Type>` | none |
| `WhenHttp` under `ForTenant` without `HttpTenant` | `the scenario has ForTenant but HarnessOptions.HttpTenant is not set, so the request can't carry the tenant. ...` | none |
| `WhenHttp` request configuration threw | `configuring the request threw <type>` | the exception |
| `WhenHttp` tracking timed out | `Wolverine tracking timed out after <TrackingTimeout> (TrackingTimeout) waiting for the request and the messages it cascaded` | `TimeoutException` |
| `WhenSent` or `WhenPublished` of a message with no route | `no Wolverine handler is registered for <Message>`, or `Wolverine has no route for <Message>, so nothing received it. ...` | `IndeterminateRoutesException`, or none |
| `WhenScheduledMessagesPlayed` with no tracked session before it | `<action> has no tracked session to play scheduled messages from (it threw, or it was a WhenQuery)` | the action's exception, if any |
| `WhenScheduledMessagesPlayed` with nothing scheduled | `<action> scheduled no messages, so there is nothing to play` | none |
| A `GivenDocument` write failed | `storing the document failed with <type>` | the write's exception |
| `WhenHttp` got an unexpected status | `expected a 2xx status, got <n>. To expect it, put ThenStatusCode(<n>) after this step.`, followed by the body | none |

## Handler exceptions

An exception thrown by a handler is captured. It must be claimed by a `ThenThrows` before any other step runs, otherwise the scenario fails at that step:

```
step 2 ThenAppended<WidgetRenamed>(…): step 1 When(FailWidget) threw WidgetException and no ThenThrows claimed it. To expect it, put ThenThrows<...>() straight after that step.
```

If nothing follows the action, the step is `end of scenario`. The `InnerException` is the handler's exception. A cascaded handler's exception comes as an `AggregateException`, shown as `AggregateException [WidgetException]`.

`WhenSent` and `WhenPublished` don't capture handler exceptions: they are data for `ThenAttempts`, `ThenRetried` and `ThenDeadLettered`.

## Assertion failures

| Assertion | Message (after the step) | Followed by |
|---|---|---|
| `ThenStreamHasEvent` | `no <Event> [matching the predicate] in the stream` | every event in the stream |
| `ThenStreamHasNoEvent` | `found <Event> [matching the predicate] in the stream, expected none` | every event in the stream |
| `ThenStreamEventCount` | `expected <n> event(s) in the stream, found <m>` | every event in the stream |
| `ThenAppended` | `no <Event> [matching the predicate] appended by <action>` | the appended events |
| `ThenNotAppended` | `found <Event> [matching the predicate] appended by <action>, expected none` | the appended events |
| `ThenAppendedCount` | `expected <n> event(s) appended by <action>, found <m>` | the appended events |
| `ThenPublished` | `<action> did not send <Message> [matching the predicate]` | every sent message |
| `ThenPublished` after a throw | `<action> threw, so there is no tracked session to check` | none |
| `ThenNotPublished` | `<action> sent <Message> [matching the predicate]` | the matching messages |
| `ThenAttempts` | `<action> ran <Message> [matching the predicate] <n> times, expected <m> attempts` | the handler activity |
| `ThenRetried` | `<action> retried <Message> [matching the predicate] <n> times, expected <m> retries` | the handler activity |
| `ThenDeadLettered` | `<action> did not dead-letter <Message> [matching the predicate] [because of <Exception>]` | the handler activity |
| `ThenDeadLettered`, not in storage | `<action> moved <Message> to the error queue, but Wolverine's dead-letter storage has no envelope <id>` | none |
| `ThenNotDeadLettered` | `<action> dead-lettered <Message> [matching the predicate]` | the handler activity |
| `ThenScheduled` | `<action> did not schedule <Message> [matching the predicate] [with a delay of <delay>]` | every scheduled message |
| `ThenDocument`, missing | `there is no <Document> with id <id> [for tenant <tenant>]` | none |
| `ThenDocument`, predicate false | `the <Document> with id <id> did not match the predicate` | the document as JSON |
| `ThenNoDocument` | `expected no <Document> with id <id> [for tenant <tenant>], but there is one` | the document as JSON |
| `ThenResult` | `the result of <action> did not match the predicate` | the response as JSON |
| `ThenResult` after a throw | `<action> threw <type>, so there is no result` | none |
| `ThenThrows`, nothing thrown | `expected <T>, but <action> threw nothing` | none |
| `ThenThrows`, wrong type | `expected <T>, but <action> threw <type>` | none |
| `ThenThrows`, predicate false | `<action> threw <T>, but it did not match the predicate` | none |
| `ThenStatusCode` | `expected status <n> from <action>, got <m>` | the response body |
| `ThenResponse` | `the body of <action> did not match the predicate` | the response body |
| `ThenResponse`, unreadable body | `the body of <action> could not be read as <TBody>: <type>` | the response body |
| `ThenResponse`, empty body | `<action> answered <status> with an empty body, so there is no <TBody> to check` | none |
| `ThenStatusCode` or `ThenResponse` after a throw | `<action> threw <type>, so there is no response` | none |

Events are listed as `v<version> <Type> <json>`; messages as `<Type> <json>`; scheduled messages as `<Type> in <delay> <json>`. Handler activity has one line per attempt, scheduled retry, dead letter and sent message, for example:

```
step 2 ThenAttempts<ChargeCard>(1): step 1 WhenSent(ChargeCard) ran ChargeCard 2 times, expected 1 attempts.
Handler activity:
  sent: ChargeCard {"CheckoutId":"…","FailuresBeforeSuccess":1}
  attempt 1: ChargeCard {"CheckoutId":"…","FailuresBeforeSuccess":1}
  attempt 2: ChargeCard {"CheckoutId":"…","FailuresBeforeSuccess":1}
  sent: CardCharged {"CheckoutId":"…","Attempts":2}
```
