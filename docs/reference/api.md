# API reference

Every public type and method in `CritterStack.TestHarness`, in the order a scenario uses them. Each method lists the stage it's on, the stage it returns, what it does, and how it fails. The XML doc comments describe the same behaviour, so IntelliSense and this page agree.

## Stages

| From | Method | To |
|---|---|---|
| (none) | `TestHarness.Setup(host, configure?)` | `IScenarioStart` |
| `IScenarioStart` | `ForTenant(tenantId)` | `IGivenStage` |
| `IScenarioStart`, `IGivenStage` | `GivenStream(id, events)`, `GivenStream<TAggregate>(id, events)` | `IGivenStage` |
| `IScenarioStart`, `IGivenStage` | `GivenDocument<TDocument>(document)` | `IGivenStage` |
| `IScenarioStart`, `IGivenStage`, `ICommandStage`, `IQueryStage<T>`, `IHttpStage` | `When(command)` | `ICommandStage` |
| `IScenarioStart`, `IGivenStage`, `ICommandStage`, `IQueryStage<T>`, `IHttpStage` | `WhenQuery<TResponse>(query)` | `IQueryStage<TResponse>` |
| `IScenarioStart`, `IGivenStage`, `ICommandStage`, `IQueryStage<T>`, `IHttpStage` | `WhenHttp(request)` | `IHttpStage` |
| `IScenarioStart`, `IGivenStage`, `ICommandStage`, `IQueryStage<T>`, `IHttpStage` | `WhenSent(message)`, `WhenPublished(message)` | `ICommandStage` |
| `ICommandStage`, `IHttpStage` | `WhenScheduledMessagesPlayed()` | `ICommandStage` |
| `IScenarioStart`, `IGivenStage` | `InStore<TStore>()` | `IGivenStage` |
| `ICommandStage`, `IQueryStage<T>`, `IHttpStage` | `InStore<TStore>()` | same stage |
| `ICommandStage`, `IQueryStage<T>`, `IHttpStage` | `ThenStreamHasEvent`, `ThenStreamHasNoEvent`, `ThenStreamEventCount`, `ThenThrows`, `ThenDocument`, `ThenNoDocument` | same stage |
| `ICommandStage`, `IHttpStage` | `ThenAppended`, `ThenNotAppended`, `ThenAppendedCount`, `ThenPublished`, `ThenNotPublished` | same stage |
| `ICommandStage`, `IHttpStage` | `ThenAttempts`, `ThenRetried`, `ThenDeadLettered`, `ThenNotDeadLettered`, `ThenScheduled` | same stage |
| `IQueryStage<T>` | `ThenResult` | `IQueryStage<T>` |
| `IHttpStage` | `ThenStatusCode`, `ThenResponse<TBody>` | `IHttpStage` |
| `ICommandStage`, `IQueryStage<T>`, `IHttpStage` | `RunAsync(ct)`, `await` | (runs the scenario) |

Calls that aren't in this table don't compile. For example, a Given after a `When`, `ThenAppended` after a `WhenQuery`, or awaiting a scenario with no `When`, `WhenQuery` or `WhenHttp`.

Nothing runs until `RunAsync` is called or the scenario is awaited.

The stage interfaces are what the harness hands back. Call them; don't implement them. New members can be added to them in a minor release.

## Stream ids

Every method that names a stream (`GivenStream`, `ThenStream*`, `ThenAppended*`) comes in three forms, so it fits the store's `Events.StreamIdentity`:

| Id | Form | Store |
|---|---|---|
| `Guid` | `GivenStream(Guid id, Func<Guid, object[]> events)`, `ThenAppended<TEvent>(Guid id, ...)` | `StreamIdentity.AsGuid` (Marten's default) |
| `string` | `GivenStream(string id, Func<string, object[]> events)`, `ThenAppended<TEvent>(string id, ...)` | `StreamIdentity.AsString` |
| strongly typed id `TId` | `GivenStream<TId>(TId id, Func<TId, object[]> events)`, `ThenAppended<TEvent, TId>(TId id, ...)` | whichever kind `TId` wraps |

- **Strongly typed ids** are any type Marten accepts as a value type identifier: a single public, gettable property that wraps a `Guid` or a `string`, such as `record struct OrderId(Guid Value)`, a Vogen or StronglyTypedId type. The harness unwraps the id as Marten does; the events factory gets the typed id back. Where an event type is named, give both type arguments (`ThenAppended<OrderShipped, OrderId>(orderId)`), because C# can't infer just one. `ThenStreamEventCount(orderId, n)` and `ThenAppendedCount(orderId, n)` infer `TId`.
- A typed id and the value it wraps name the same stream, so `GivenStream(orderId, ...)` and `ThenAppendedCount(orderId.Value, 1)` agree.
- **Fails when the scenario is built:** `ArgumentException` for a blank string id, a `TId` that isn't a single-value wrapper, or one that wraps anything but a `Guid` or `string` (or an empty string); `ArgumentNullException` for a null id.
- **Fails before any step runs (not claimable):** an id of the wrong kind for the store, for example a `string` on a `Guid` store. See [failure messages](failure-messages.md#infrastructure-failures).
- Step labels show a `Guid` as is, a `string` in quotes (`"order-17"`) and a typed id with its type (`OrderId(3f0c…)`).

The sections below list the `Guid` form. The `string` and typed forms behave the same.

## Stores

A scenario starts on the host's main `IDocumentStore`. Services that keep data in ancillary stores (`AddMartenStore<TStore>()`) switch with `InStore<TStore>()`:

```csharp
await TestHarness.Setup(host)
    .GivenStream<Widget>(widgetId, ...)         // main store
    .InStore<ILedgerStore>()
    .GivenStream<Ledger>(ledgerId, ...)         // ledger store
    .When(() => new PostEntry(ledgerId, 10m))   // Wolverine's [MartenStore] routing picks the handler's store
    .ThenAppended<EntryPosted>(ledgerId)        // still the ledger store
    .InStore<IDocumentStore>()
    .ThenStreamEventCount(widgetId, 1);         // back to the main store
```

- `InStore` changes the store for the stream steps after it (`GivenStream`, `ThenStream*`, `ThenAppended*`) until the next `InStore`, across `When`, `WhenQuery` and `WhenHttp`. `InStore<IDocumentStore>()` is the main store. Commands, queries and requests are unaffected.
- Projection sync covers the main store, every store named by `InStore`, and every store added with `HarnessOptions.UseStore<TStore>()`, in that order. Each store uses its own daemon if the host runs one, otherwise a temporary daemon from that store.
- The same stream id in two stores is two streams. Sessions use the scenario's tenant in every store. Stream ids are checked against the step's store's `StreamIdentity`, and its events are shown with that store's serializer.
- Labels of steps outside the main store end in ` in TStore`, for example `ThenAppended<EntryPosted>(3f0c…) in ILedgerStore`.
- **Fails:** `InStore` throws `InvalidOperationException` at once if `TStore` isn't registered in the host, naming the type and `AddMartenStore<TStore>()`. A projection error in an ancillary store fails the next action with `projection sync (<mode>) of TStore failed with …`.

## `TestHarness`

### `Setup(IHost host, Action<HarnessOptions>? configure = null)`

- **Returns:** `IScenarioStart`.
- **Does:** starts recording a scenario against `host`. The harness never starts, stops or disposes the host. An `IAlbaHost` is an `IHost`.
- **Fails:** `ArgumentNullException` if `host` is null; `InvalidOperationException` if a store added with `UseStore<TStore>()` isn't registered.

## `IScenarioStart`

Everything on `IGivenStage`, plus:

### `ForTenant(string tenantId)`

- **Returns:** `IGivenStage` (so it can only be called once, before any Given).
- **Does:** runs every step as `tenantId`. Givens and Then reads use `LightweightSession(tenantId)`, `When` uses `InvokeForTenantAsync`, `WhenQuery` uses `InvokeForTenantAsync<T>`, and `WhenHttp` applies `HarnessOptions.HttpTenant` to the request. Without it, the scenario uses Marten's default tenant.
- **Fails:** `ArgumentException` if `tenantId` is null or white space.

## `IGivenStage`

### `GivenStream(Guid id, Func<Guid, object[]> events)`

### `GivenStream<TAggregate>(Guid id, Func<Guid, object[]> events)`

Also `GivenStream(string id, Func<string, object[]> events)`, `GivenStream<TAggregate>(string id, ...)`, `GivenStream<TId>(TId id, Func<TId, object[]> events)` and `GivenStream<TAggregate, TId>(TId id, ...)` (see [stream ids](#stream-ids)).

- **Returns:** `IGivenStage`.
- **Does:** writes the events to stream `id` in one `SaveChangesAsync`. The scenario's first Given for an id starts the stream (`StartStream`, or `StartStream<TAggregate>`); later Givens for the same id append. `TAggregate` is ignored on an append. Marks projections as needing a sync.
- **Fails (at once, not claimable):** the events factory throws; the write fails, for example `ExistingStreamIdCollisionException` if the id already exists in the database.

### `GivenDocument<TDocument>(TDocument document)`

- **Returns:** `IGivenStage`.
- **Does:** stores the document (`Store`, an upsert) for the scenario's tenant in the current store, in its own `SaveChangesAsync`. Use it for reference data a handler reads, or for a saga document at a given step. It doesn't mark projections as needing a sync.
- **Fails (at once, not claimable):** `document` is null (`ArgumentNullException`, at the call); the write fails: `storing the document failed with <type>`.

### `When(Func<object> command)`

- **Returns:** `ICommandStage`.
- **Does:** syncs projections if anything was written since the last sync; snapshots the version of every stream a later `ThenAppended*` on this stage reads; invokes the command under Wolverine tracking (`TrackingTimeout`, plus `IncludeExternalTransports()` if `IncludeExternalMessages`). A handler exception is captured for `ThenThrows`.
- **Fails (at once, not claimable):** the factory throws or returns null; no handler is registered; tracking times out; projection sync fails.
- **Cascaded failures:** a failure in a cascaded message is captured as an `AggregateException` for `ThenThrows`. The action's tracked session is kept, so after the claim `ThenAttempts`, `ThenDeadLettered`, `ThenPublished` and the rest still read it. Tracking ends when nothing is in flight; a message an error policy rescheduled for later (`ScheduleRetry`) counts as done (see [scheduled messages](#thenscheduledtmessagefunctmessage-bool-predicate--null-timespan-delay--null)).

### `WhenSent(Func<object> message)`

### `WhenPublished(Func<object> message)`

- **Returns:** `ICommandStage`.
- **Does:** like `When`, but sends the message to the endpoint Wolverine routes it to (`SendAsync`), or publishes it to every routed endpoint (`PublishAsync`), with `DeliveryOptions.TenantId` under `ForTenant`. The handler runs from its queue, so its full error policy applies: retries with cooldown, scheduled retries, the error queue and custom actions. Handler failures are recorded for `ThenAttempts`, `ThenRetried` and `ThenDeadLettered`, not captured: there is nothing for `ThenThrows` to claim. The message sent here doesn't count for `ThenPublished` or `ThenNotPublished`.
- **Fails (at once, not claimable):** the factory throws or returns null; the message has no route; tracking times out; projection sync fails.

### `WhenQuery<TResponse>(Func<object> query)`

- **Returns:** `IQueryStage<TResponse>`.
- **Does:** syncs projections if needed, invokes the query with `InvokeAsync<object>` (or `InvokeForTenantAsync<object>`), and stores the response. A `null` response is stored as `default(TResponse)`. A handler exception is captured for `ThenThrows`.
- **Fails (at once, not claimable):** the factory throws or returns null; no handler is registered; projection sync fails; the handler returns a non-null value that isn't a `TResponse`.

### `WhenHttp(Action<Alba.Scenario> request)`

- **Returns:** `IHttpStage`.
- **Does:** syncs projections if needed; snapshots the streams a later `ThenAppended*` on this stage reads; sends the request through the host's Alba pipeline (`IAlbaHost.Scenario`) under Wolverine tracking, so cascaded messages are waited for and recorded. Under `ForTenant`, applies `HarnessOptions.HttpTenant` after `request`. Alba's own status check is turned off and the response is kept for `ThenStatusCode` and `ThenResponse`. An exception thrown by the endpoint is captured for `ThenThrows`.
- **Status rule:** without a `ThenStatusCode` before the next action, a status outside 200 to 299 fails at once. With one, any status is accepted here and `ThenStatusCode` decides.
- **Fails (at once, not claimable):** the host isn't an `IAlbaHost`; `ForTenant` is set but `HttpTenant` isn't; `request` or `HttpTenant` throws; tracking times out; projection sync fails; an unexpected non-2xx status.

## `IThenStage<TSelf>` (on `ICommandStage`, `IQueryStage<T>` and `IHttpStage`)

Whole-stream assertions read the full stream with `FetchStreamAsync`, including events from Givens and earlier commands. Each also takes a `string` id or a typed id (`ThenStreamHasEvent<TEvent, TId>`, `ThenStreamHasNoEvent<TEvent, TId>`, `ThenStreamEventCount<TId>`), see [stream ids](#stream-ids).

### `ThenStreamHasEvent<TEvent>(Guid id, Func<TEvent, bool>? predicate = null)`

- **Passes when:** the stream has at least one `TEvent` matching `predicate` (any `TEvent` if null).
- **Failure message:** `no TEvent [matching the predicate] in the stream`, followed by every event in the stream.

### `ThenStreamHasNoEvent<TEvent>(Guid id, Func<TEvent, bool>? predicate = null)`

- **Passes when:** no `TEvent` in the stream matches `predicate`.
- **Failure message:** `found TEvent [matching the predicate] in the stream, expected none`, followed by every event.

### `ThenStreamEventCount(Guid id, int expected)`

- **Passes when:** the stream has exactly `expected` events. A missing stream has 0.

### `ThenThrows<TException>(Func<TException, bool>? predicate = null)`

- **Passes when:** the most recent `When`, `WhenQuery` or `WhenHttp` captured an exception that is a `TException` (or a subclass), or, for a cascaded handler's `AggregateException`, has a `TException` among its inner exceptions, and `predicate` (if any) returns true for that exception.
- **Effect:** claims the exception, so later Thens run normally.
- **Failure messages:** `expected TException, but <action> threw nothing`; `expected TException, but <action> threw <type>`; `<action> threw TException, but it did not match the predicate`.

### `ThenDocument<TDocument>(object id, Func<TDocument, bool>? predicate = null)`

- **Does:** syncs projections if anything was written since the last sync, then loads the document by `id` (`LoadAsync<TDocument>(object)`) for the scenario's tenant from the current store.
- **Passes when:** the document exists and `predicate` (if any) returns true for it.
- **Failure messages:** `there is no <Document> with id <id> [for tenant <tenant>]`; `the <Document> with id <id> did not match the predicate`, followed by the document as JSON.

### `ThenNoDocument<TDocument>(object id)`

- **Passes when:** there is no document with `id` for the scenario's tenant in the current store, for example because a saga completed.
- **Failure message:** `expected no <Document> with id <id> [for tenant <tenant>], but there is one`, followed by the document as JSON.

### `When(...)`, `WhenQuery<T>(...)`, `WhenHttp(...)`, `WhenSent(...)`, `WhenPublished(...)`

The same as on `IGivenStage`.

## `ICommandStage`

The stage after `When`, `WhenSent`, `WhenPublished` and `WhenScheduledMessagesPlayed`. Appended-event assertions only see events the most recent action appended: the harness snapshots each stream's version before the `When` and reads from the next version on. Each also takes a `string` id or a typed id (`ThenAppended<TEvent, TId>`, `ThenNotAppended<TEvent, TId>`, `ThenAppendedCount<TId>`), see [stream ids](#stream-ids).

### `ThenAppended<TEvent>(Guid id, Func<TEvent, bool>? predicate = null)`

- **Passes when:** the most recent `When` appended at least one matching `TEvent` to the stream.
- **Failure message:** `no TEvent [matching the predicate] appended by <action>`, followed by the appended events.

### `ThenNotAppended<TEvent>(Guid id, Func<TEvent, bool>? predicate = null)`

- **Passes when:** the most recent `When` appended no matching `TEvent`.

### `ThenAppendedCount(Guid id, int expected)`

- **Passes when:** the most recent `When` appended exactly `expected` events to the stream.

### `ThenPublished<TMessage>(Func<TMessage, bool>? predicate = null)`

- **Passes when:** the tracked session's `Sent` records hold at least one matching `TMessage`.
- **Failure messages:** `<action> did not send TMessage [matching the predicate]`, followed by every sent message; `<action> threw, so there is no tracked session to check`.
- **Waits for late failure events:** when the action recorded a failure (a dead letter, discard or requeue), tracking waits up to a second for every message type a `ThenPublished` after it expects, because an error policy's `And(...)` action publishes after the dead-letter record.

### `ThenNotPublished<TMessage>(Func<TMessage, bool>? predicate = null)`

- **Passes when:** the tracked session's `Sent` records hold no matching `TMessage`.
- **Failure message:** `<action> sent TMessage [matching the predicate]`, followed by the matching messages.

The assertions below read the most recent action's tracked session too, and fail with `<action> threw, so there is no tracked session to check` when it has none. Their failures list the action's handler activity: one line per attempt, scheduled retry, dead letter and sent message, with the message as JSON.

### `ThenAttempts<TMessage>(int expected, Func<TMessage, bool>? predicate = null)`

- **Passes when:** handlers started `expected` times for matching `TMessage` messages: first runs and retries, counted from `ExecutionStarted` records.
- **Failure message:** `<action> ran TMessage [matching the predicate] <n> times, expected <expected> attempts`.

### `ThenRetried<TMessage>(int expected, Func<TMessage, bool>? predicate = null)`

- **Passes when:** `expected` of those runs were retries (each matching message's attempts after its first).
- **Failure message:** `<action> retried TMessage [matching the predicate] <n> times, expected <expected> retries`.

### `ThenDeadLettered<TMessage>(Func<TMessage, bool>? predicate = null)`

### `ThenDeadLettered<TMessage, TException>(Func<TMessage, bool>? predicate = null)`

- **Passes when:** the action moved a matching `TMessage` to the error queue (a `MovedToErrorQueue` record), because of a `TException` (or a subclass, or one inside an `AggregateException`) for the second form. When the host has durable message storage (anything but Wolverine's `NullMessageStore`), the envelope must also be in Wolverine's dead-letter storage.
- **Failure messages:** `<action> did not dead-letter TMessage [matching the predicate] [because of TException]`; `<action> moved TMessage to the error queue, but Wolverine's dead-letter storage has no envelope <id>`.

### `ThenNotDeadLettered<TMessage>(Func<TMessage, bool>? predicate = null)`

- **Passes when:** the action moved no matching `TMessage` to the error queue.
- **Failure message:** `<action> dead-lettered TMessage [matching the predicate]`.

### `ThenScheduled<TMessage>(Func<TMessage, bool>? predicate = null, TimeSpan? delay = null)`

- **Passes when:** the action scheduled a matching `TMessage` for later: a delayed send (`ScheduleAsync`, `DeliveryOptions.ScheduleDelay`), a saga timeout (`TimeoutMessage`), or a retry an error policy scheduled (`ScheduleRetry`). With `delay`, the scheduled delay must be within one second of it. The delay is the one the message was sent with; for a scheduled retry, the time from the failure to the scheduled time.
- **Failure message:** `<action> did not schedule TMessage [matching the predicate] [with a delay of <delay>]`, followed by every scheduled message as `<Type> in <delay> <json>`.
- **Note:** scheduled messages never run on their own during a scenario, and an action ends without waiting for them.

### `WhenScheduledMessagesPlayed()`

- **Returns:** `ICommandStage`.
- **Does:** plays the messages the most recent `When`, `WhenHttp`, `WhenSent` or `WhenPublished` scheduled, now, with Wolverine's `ITrackedSession.PlayScheduledMessagesAsync`: a message for a local queue is invoked inline (only `Retry` and `RetryWithCooldown` apply there), any other is sent to its endpoint, each with its original tenant. The play is the new action: the Thens after it refer to it, and a later `WhenScheduledMessagesPlayed` plays what it scheduled. A handler exception is captured for `ThenThrows`, as for `When`.
- **Fails (at once, not claimable):** the previous action has no tracked session (it threw, or it was a `WhenQuery`); it scheduled nothing (`<action> scheduled no messages, so there is nothing to play`); tracking times out.

## `IQueryStage<TResponse>`

### `ThenResult(Func<TResponse, bool> predicate)`

- **Passes when:** `predicate` returns true for the most recent `WhenQuery`'s response (which may be `null`).
- **Failure messages:** `the result of <action> did not match the predicate`, followed by the response as JSON; `<action> threw <type>, so there is no result`.

## `IHttpStage`

Everything on `IThenStage<IHttpStage>`, plus `ThenAppended`, `ThenNotAppended`, `ThenAppendedCount`, `ThenPublished`, `ThenNotPublished`, `ThenAttempts`, `ThenRetried`, `ThenDeadLettered`, `ThenNotDeadLettered`, `ThenScheduled` and `WhenScheduledMessagesPlayed`, which behave exactly as on `ICommandStage` but refer to the most recent `WhenHttp`.

### `ThenStatusCode(int expected)`

- **Passes when:** the most recent `WhenHttp`'s response status is `expected`.
- **Effect:** lets that `WhenHttp` accept a non-2xx status.
- **Failure messages:** `expected status <n> from <action>, got <m>`, followed by the response body; `<action> threw <type>, so there is no response`.

### `ThenResponse<TBody>(Func<TBody, bool> predicate)`

- **Passes when:** the body of the most recent `WhenHttp`'s response, read as JSON into `TBody` with the host's HTTP serializer (`IScenarioResult.ReadAsJsonAsync<TBody>`), makes `predicate` return true.
- **Failure messages:** `the body of <action> did not match the predicate`, followed by the body; `the body of <action> could not be read as <TBody>: <type>`; `<action> answered <status> with an empty body, so there is no <TBody> to check`; `<action> threw <type>, so there is no response`.

## `IScenario`

### `RunAsync(CancellationToken cancellationToken = default)`

- **Does:** runs every recorded step in order.
- **Fails:** `HarnessAssertionException` for the first failing step. See [failure messages](failure-messages.md).

### `GetAwaiter()`

- **Does:** lets the scenario be awaited directly: `await scenario` is `await scenario.RunAsync()`.

## `HarnessOptions`

See [harness options](harness-options.md).

## `HarnessAssertionException`

The only exception the harness throws for a failing scenario. `Message` starts with the step (`step 3 ThenAppended<WidgetRenamed>(...)`, or `end of scenario`). `InnerException` is the original exception when one caused the failure.
