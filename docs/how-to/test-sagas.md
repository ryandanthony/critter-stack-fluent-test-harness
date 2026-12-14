# How to test sagas

A Wolverine saga is a Marten document. Check its state with `ThenDocument`, check it's gone with `ThenNoDocument`, and start it at any step with `GivenDocument`. The messages a step sends are checked with `ThenPublished`, `ThenNotPublished` and `ThenScheduled`.

## Start a saga

<!-- Test: WorkflowHowToSamples.TestSagas_start -->
```csharp
await TestHarness
    .Setup(fixture.Host)
    .When(() => new PlaceCheckout(id))
    .ThenDocument<Checkout>(id, c => c.Step == CheckoutSteps.AwaitingPayment)
    .ThenPublished<RequestPayment>(m => m.CheckoutId == id)
    .ThenScheduled<CheckoutTimedOut>(m => m.CheckoutId == id, TimeSpan.FromMinutes(15));
```

A saga's `TimeoutMessage` is a scheduled message, so `ThenScheduled` sees it with its delay.

## Start from a given step

Store the saga at the step you want to test, then send the message for that step. `WhenSent` runs it through the saga's queue, the same way it runs in production:

<!-- Test: WorkflowHowToSamples.TestSagas_given_step -->
```csharp
await TestHarness
    .Setup(fixture.Host)
    .GivenDocument(new Checkout { Id = id, Step = CheckoutSteps.AwaitingShipment })
    .WhenSent(() => new CheckoutShipped(id))
    .ThenPublished<CheckoutCompleted>(m => m.CheckoutId == id)
    .ThenNoDocument<Checkout>(id);
```

When the saga calls `MarkCompleted()`, Wolverine deletes the document, so `ThenNoDocument` proves it completed.

## Things that must not happen

<!-- Test: WorkflowHowToSamples.TestSagas_not_published -->
```csharp
await TestHarness
    .Setup(fixture.Host)
    .GivenDocument(new Checkout { Id = id, Step = CheckoutSteps.AwaitingPayment })
    .WhenSent(() => new CheckoutShipped(id))
    .ThenDocument<Checkout>(id, c => c.Step == CheckoutSteps.AwaitingPayment)
    .ThenNotPublished<CheckoutCompleted>();
```

## Timeouts

`WhenScheduledMessagesPlayed` delivers what the previous action scheduled, now. Use it to fire a timeout without waiting:

<!-- Test: WorkflowHowToSamples.TestSagas_timeout -->
```csharp
await TestHarness
    .Setup(fixture.Host)
    .When(() => new PlaceCheckout(id))
    .WhenScheduledMessagesPlayed() // the 15-minute timeout fires now
    .ThenPublished<CheckoutFailed>(m => m.CheckoutId == id && m.Reason == "timeout")
    .ThenNoDocument<Checkout>(id);
```

Documents follow `ForTenant` and `InStore<TStore>()`, like streams do.
