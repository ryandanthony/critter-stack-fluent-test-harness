# How to test retries and dead letters

## Send the message through its queue

`When` invokes a command inline, so only its handler's inline retries apply. To test the whole error policy (retries with cooldown, scheduled retries, the error queue, `And(...)` actions), send the message to its queue with `WhenSent`, or publish it with `WhenPublished`. A handler failure is then recorded, not thrown, so there is nothing for `ThenThrows` to claim.

The host needs the message routed to a queue. Durable local queues (`UseDurableLocalQueues()`) give you the error queue in Wolverine's message storage, which `ThenDeadLettered` also checks.

## Retries that recover

<!-- Test: WorkflowHowToSamples.TestRetries_recover -->
```csharp
await TestHarness
    .Setup(fixture.Host)
    .WhenSent(() => new ChargeCard(id, FailuresBeforeSuccess: 2))
    .ThenAttempts<ChargeCard>(3, m => m.CheckoutId == id)
    .ThenRetried<ChargeCard>(2, m => m.CheckoutId == id)
    .ThenNotDeadLettered<ChargeCard>()
    .ThenPublished<CardCharged>(e => e.CheckoutId == id)
    .ThenNotPublished<ChargeFailed>();
```

`ThenAttempts` counts every run of the handler, the first included. `ThenRetried` counts only the runs after the first. If other tests on the same host send the same message type, pass a predicate so you only count your own.

## Retries that run out

<!-- Test: WorkflowHowToSamples.TestRetries_dead_letter -->
```csharp
await TestHarness
    .Setup(fixture.Host)
    .WhenSent(() => new ChargeCard(id, FailuresBeforeSuccess: int.MaxValue))
    .ThenAttempts<ChargeCard>(3, m => m.CheckoutId == id)
    .ThenDeadLettered<ChargeCard, StepFailedException>(m => m.CheckoutId == id)
    .ThenPublished<ChargeFailed>(e => e.CheckoutId == id && e.Reason == "retries-exhausted")
    .ThenNotPublished<CardCharged>();
```

The exception type is optional: `ThenDeadLettered<ChargeCard>()` accepts any. A failure event that your policy publishes with `And(...)` is sent after the message is dead-lettered. The harness waits up to a second for it when a `ThenPublished` after the action expects it.

## A failing cascaded step

Under `When`, a cascaded message still runs through its queue with its full policy. The failure also reaches the `When` as an exception, so claim it first:

<!-- Test: WorkflowHowToSamples.TestRetries_cascaded -->
```csharp
await TestHarness
    .Setup(fixture.Host)
    .When(() => new StartCharge(id, FailuresBeforeSuccess: int.MaxValue))
    .ThenThrows<StepFailedException>() // claim the failure first
    .ThenAttempts<ChargeCard>(3)
    .ThenDeadLettered<ChargeCard>();
```

## Scheduled retries

A `ScheduleRetry` policy puts the message back for later. The action ends without waiting for it. Assert the schedule with `ThenScheduled`, then run it now with `WhenScheduledMessagesPlayed`:

<!-- Test: WorkflowHowToSamples.TestRetries_scheduled -->
```csharp
await TestHarness
    .Setup(fixture.Host)
    .WhenSent(() => new ReserveStock(id, FailuresBeforeSuccess: 1))
    .ThenScheduled<ReserveStock>(m => m.CheckoutId == id, TimeSpan.FromHours(1))
    .ThenNotPublished<StockReserved>()
    .WhenScheduledMessagesPlayed() // runs the retry now
    .ThenPublished<StockReserved>(e => e.CheckoutId == id);
```

The delay must match to within one second. Played messages for a local queue are invoked inline, so after the play only `Retry` and `RetryWithCooldown` apply.

See the [API reference](../reference/api.md#thenattemptstmessageint-expected-functmessage-bool-predicate--null) for every assertion and its failure message. Why it works this way: [ADR-0021](../architecture-decision-log/ADR-0021-send-under-tracking-records-failures.md) and [ADR-0022](../architecture-decision-log/ADR-0022-attempts-and-completion-from-tracking-records.md).
