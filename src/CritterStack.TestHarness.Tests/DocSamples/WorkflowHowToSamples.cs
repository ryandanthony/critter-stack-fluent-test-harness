// -----------------------------------------------------------------------
// <copyright file="WorkflowHowToSamples.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

#pragma warning disable MA0006 // Samples use == on strings, as readers' own tests would.

using CritterStack.TestHarness.Tests.Infrastructure;
using CritterStack.TestHarness.Tests.TestDomain;

namespace CritterStack.TestHarness.Tests.DocSamples;

/// <summary>
/// Backs every C# block in the retry, dead-letter and saga how-to guides. They run on the workflow host, which has
/// durable local queues and per-handler error policies. Each test names the page and block it backs.
/// </summary>
/// <param name="fixture">The host fixture.</param>
[Collection(nameof(WorkflowCollection))]
public sealed class WorkflowHowToSamples(WorkflowHostFixture fixture)
{
    // Sample: test-retries-and-dead-letters.md, "Retries that recover".
    [Fact]
    [Trait("business_value", "The retries guide's recovering sample works as written.")]
    public async Task TestRetries_recover()
    {
        var id = Guid.NewGuid();

        await TestHarness
            .Setup(fixture.Host)
            .WhenSent(() => new ChargeCard(id, FailuresBeforeSuccess: 2))
            .ThenAttempts<ChargeCard>(3, m => m.CheckoutId == id)
            .ThenRetried<ChargeCard>(2, m => m.CheckoutId == id)
            .ThenNotDeadLettered<ChargeCard>()
            .ThenPublished<CardCharged>(e => e.CheckoutId == id)
            .ThenNotPublished<ChargeFailed>();
    }

    // Sample: test-retries-and-dead-letters.md, "Retries that run out".
    [Fact]
    [Trait("business_value", "The retries guide's dead-letter sample works as written.")]
    public async Task TestRetries_dead_letter()
    {
        var id = Guid.NewGuid();

        await TestHarness
            .Setup(fixture.Host)
            .WhenSent(() => new ChargeCard(id, FailuresBeforeSuccess: int.MaxValue))
            .ThenAttempts<ChargeCard>(3, m => m.CheckoutId == id)
            .ThenDeadLettered<ChargeCard, StepFailedException>(m => m.CheckoutId == id)
            .ThenPublished<ChargeFailed>(e => e.CheckoutId == id && e.Reason == "retries-exhausted")
            .ThenNotPublished<CardCharged>();
    }

    // Sample: test-retries-and-dead-letters.md, "A failing cascaded step".
    [Fact]
    [Trait("business_value", "The retries guide's cascaded-failure sample works as written.")]
    public async Task TestRetries_cascaded()
    {
        var id = Guid.NewGuid();

        await TestHarness
            .Setup(fixture.Host)
            .When(() => new StartCharge(id, FailuresBeforeSuccess: int.MaxValue))
            .ThenThrows<StepFailedException>() // claim the failure first
            .ThenAttempts<ChargeCard>(3)
            .ThenDeadLettered<ChargeCard>();
    }

    // Sample: test-retries-and-dead-letters.md, "Scheduled retries".
    [Fact]
    [Trait("business_value", "The retries guide's scheduled-retry sample works as written.")]
    public async Task TestRetries_scheduled()
    {
        var id = Guid.NewGuid();

        await TestHarness
            .Setup(fixture.Host)
            .WhenSent(() => new ReserveStock(id, FailuresBeforeSuccess: 1))
            .ThenScheduled<ReserveStock>(m => m.CheckoutId == id, TimeSpan.FromHours(1))
            .ThenNotPublished<StockReserved>()
            .WhenScheduledMessagesPlayed() // runs the retry now
            .ThenPublished<StockReserved>(e => e.CheckoutId == id);
    }

    // Sample: test-sagas.md, "Start a saga".
    [Fact]
    [Trait("business_value", "The saga guide's start sample works as written.")]
    public async Task TestSagas_start()
    {
        var id = Guid.NewGuid();

        await TestHarness
            .Setup(fixture.Host)
            .When(() => new PlaceCheckout(id))
            .ThenDocument<Checkout>(id, c => c.Step == CheckoutSteps.AwaitingPayment)
            .ThenPublished<RequestPayment>(m => m.CheckoutId == id)
            .ThenScheduled<CheckoutTimedOut>(m => m.CheckoutId == id, TimeSpan.FromMinutes(15));
    }

    // Sample: test-sagas.md, "Start from a given step".
    [Fact]
    [Trait("business_value", "The saga guide's given-step sample works as written.")]
    public async Task TestSagas_given_step()
    {
        var id = Guid.NewGuid();

        await TestHarness
            .Setup(fixture.Host)
            .GivenDocument(new Checkout { Id = id, Step = CheckoutSteps.AwaitingShipment })
            .WhenSent(() => new CheckoutShipped(id))
            .ThenPublished<CheckoutCompleted>(m => m.CheckoutId == id)
            .ThenNoDocument<Checkout>(id);
    }

    // Sample: test-sagas.md, "Things that must not happen".
    [Fact]
    [Trait("business_value", "The saga guide's out-of-order sample works as written.")]
    public async Task TestSagas_not_published()
    {
        var id = Guid.NewGuid();

        await TestHarness
            .Setup(fixture.Host)
            .GivenDocument(new Checkout { Id = id, Step = CheckoutSteps.AwaitingPayment })
            .WhenSent(() => new CheckoutShipped(id))
            .ThenDocument<Checkout>(id, c => c.Step == CheckoutSteps.AwaitingPayment)
            .ThenNotPublished<CheckoutCompleted>();
    }

    // Sample: test-sagas.md, "Timeouts".
    [Fact]
    [Trait("business_value", "The saga guide's timeout sample works as written.")]
    public async Task TestSagas_timeout()
    {
        var id = Guid.NewGuid();

        await TestHarness
            .Setup(fixture.Host)
            .When(() => new PlaceCheckout(id))
            .WhenScheduledMessagesPlayed() // the 15-minute timeout fires now
            .ThenPublished<CheckoutFailed>(m => m.CheckoutId == id && m.Reason == "timeout")
            .ThenNoDocument<Checkout>(id);
    }
}
