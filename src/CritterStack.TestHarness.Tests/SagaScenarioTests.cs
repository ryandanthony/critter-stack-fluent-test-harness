// -----------------------------------------------------------------------
// <copyright file="SagaScenarioTests.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using CritterStack.TestHarness.Tests.Infrastructure;
using CritterStack.TestHarness.Tests.TestDomain;
using static CritterStack.TestHarness.Tests.Scenarios;

namespace CritterStack.TestHarness.Tests;

/// <summary>
/// The saga scenarios ADR-0025 asks of a service, against the Marten-persisted <see cref="Checkout"/> saga: start,
/// transition, out of order, late and unknown messages, timeout and completion, plus <c>GivenDocument</c>,
/// <c>ThenDocument</c> and <c>ThenNoDocument</c> in general.
/// </summary>
/// <param name="fixture">The host fixture.</param>
[Collection(nameof(WorkflowCollection))]
public sealed class SagaScenarioTests(WorkflowHostFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("business_value", "Starting the saga creates its document at the first step, sends the first command and schedules the timeout.")]
    public async Task Start_creates_the_saga_and_schedules_its_timeout()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .When(() => new PlaceCheckout(id))
            .ThenDocument<Checkout>(id, c => Is(c.Step, CheckoutSteps.AwaitingPayment))
            .ThenPublished<RequestPayment>(m => m.CheckoutId == id)
            .ThenScheduled<CheckoutTimedOut>(m => m.CheckoutId == id, Checkout.Timeout)
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "A saga given at a step moves to the next step and sends the next command.")]
    public async Task Transition_moves_the_saga_on()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .GivenDocument(new Checkout { Id = id, Step = CheckoutSteps.AwaitingPayment })
            .WhenSent(() => new PaymentReceived(id))
            .ThenDocument<Checkout>(id, c => Is(c.Step, CheckoutSteps.AwaitingShipment))
            .ThenPublished<RequestShipment>(m => m.CheckoutId == id)
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "A step event the saga isn't waiting for changes nothing and sends nothing.")]
    public async Task Out_of_order_event_changes_nothing()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .GivenDocument(new Checkout { Id = id, Step = CheckoutSteps.AwaitingPayment })
            .WhenSent(() => new CheckoutShipped(id))
            .ThenDocument<Checkout>(id, c => Is(c.Step, CheckoutSteps.AwaitingPayment))
            .ThenNotPublished<CheckoutCompleted>()
            .ThenNotDeadLettered<CheckoutShipped>()
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "The last step completes the saga: the outcome is published and the document is gone.")]
    public async Task Completion_publishes_the_outcome_and_deletes_the_saga()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .GivenDocument(new Checkout { Id = id, Step = CheckoutSteps.AwaitingShipment })
            .WhenSent(() => new CheckoutShipped(id))
            .ThenPublished<CheckoutCompleted>(m => m.CheckoutId == id)
            .ThenNoDocument<Checkout>(id)
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "A message for a saga that never existed hits NotFound: dropped without error or side effects.")]
    public async Task Message_for_an_unknown_saga_is_dropped()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .WhenSent(() => new PaymentReceived(id))
            .ThenAttempts<PaymentReceived>(1)
            .ThenNotDeadLettered<PaymentReceived>()
            .ThenNotPublished<RequestShipment>()
            .ThenNoDocument<Checkout>(id)
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "Playing the scheduled timeout mid-flight fails the saga and completes it.")]
    public async Task Timeout_fails_and_completes_the_saga()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .When(() => new PlaceCheckout(id))
            .WhenScheduledMessagesPlayed()
            .ThenPublished<CheckoutFailed>(m => m.CheckoutId == id && Is(m.Reason, "timeout"))
            .ThenNoDocument<Checkout>(id)
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "A timeout that arrives after the saga finished hits NotFound and publishes nothing.")]
    public async Task Late_timeout_is_dropped()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .GivenDocument(new Checkout { Id = id, Step = CheckoutSteps.AwaitingShipment })
            .WhenSent(() => new CheckoutShipped(id))
            .ThenNoDocument<Checkout>(id)
            .WhenSent(() => new CheckoutTimedOut(id))
            .ThenNotPublished<CheckoutFailed>()
            .ThenNotDeadLettered<CheckoutTimedOut>()
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "The whole saga runs through one scenario, start to completion.")]
    public async Task Happy_path_end_to_end()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .When(() => new PlaceCheckout(id))
            .WhenSent(() => new PaymentReceived(id))
            .ThenPublished<RequestShipment>(m => m.CheckoutId == id)
            .WhenSent(() => new CheckoutShipped(id))
            .ThenPublished<CheckoutCompleted>(m => m.CheckoutId == id)
            .ThenNoDocument<Checkout>(id)
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "Documents follow ForTenant: a saga given for one tenant is invisible to another.")]
    public async Task Documents_are_tenant_scoped()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .ForTenant("red")
            .GivenDocument(new Checkout { Id = id, Step = CheckoutSteps.AwaitingPayment })
            .WhenSent(() => new PaymentReceived(id))
            .ThenDocument<Checkout>(id, c => Is(c.Step, CheckoutSteps.AwaitingShipment))
            .RunAsync(Ct);

        await TestHarness.Setup(fixture.Host)
            .ForTenant("blue")
            .WhenSent(() => new PaymentReceived(id))
            .ThenNotPublished<RequestShipment>()
            .ThenNoDocument<Checkout>(id)
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "A missing document fails ThenDocument, naming the type, id and tenant.")]
    public async Task Missing_document_fails()
    {
        var id = Guid.NewGuid();

        var failure = await FailsAsync(TestHarness.Setup(fixture.Host)
            .ForTenant("green")
            .WhenSent(() => new PaymentReceived(id))
            .ThenDocument<Checkout>(id));

        Assert.Contains($"step 2 ThenDocument<Checkout>({id})", failure.Message, StringComparison.Ordinal);
        Assert.Contains($"there is no Checkout with id {id} for tenant green", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("business_value", "A document that doesn't match fails and shows it as JSON.")]
    public async Task Non_matching_document_fails_with_its_json()
    {
        var id = Guid.NewGuid();

        var failure = await FailsAsync(TestHarness.Setup(fixture.Host)
            .GivenDocument(new Checkout { Id = id, Step = CheckoutSteps.AwaitingPayment })
            .WhenSent(() => new CheckoutShipped(id))
            .ThenDocument<Checkout>(id, c => Is(c.Step, CheckoutSteps.AwaitingShipment)));

        Assert.Contains("did not match the predicate", failure.Message, StringComparison.Ordinal);
        Assert.Contains(CheckoutSteps.AwaitingPayment, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("business_value", "A document that still exists fails ThenNoDocument and shows it.")]
    public async Task Existing_document_fails_ThenNoDocument()
    {
        var id = Guid.NewGuid();

        var failure = await FailsAsync(TestHarness.Setup(fixture.Host)
            .When(() => new PlaceCheckout(id))
            .ThenNoDocument<Checkout>(id));

        Assert.Contains($"expected no Checkout with id {id}, but there is one", failure.Message, StringComparison.Ordinal);
        Assert.Contains(CheckoutSteps.AwaitingPayment, failure.Message, StringComparison.Ordinal);
    }
}
