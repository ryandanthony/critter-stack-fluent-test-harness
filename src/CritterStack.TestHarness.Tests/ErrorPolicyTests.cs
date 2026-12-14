// -----------------------------------------------------------------------
// <copyright file="ErrorPolicyTests.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using CritterStack.TestHarness.Tests.Infrastructure;
using CritterStack.TestHarness.Tests.TestDomain;
using static CritterStack.TestHarness.Tests.Scenarios;

namespace CritterStack.TestHarness.Tests;

/// <summary>
/// <c>WhenSent</c>, <c>WhenPublished</c> and the retry, dead-letter, schedule and negative-publish assertions, on the
/// host with durable local queues and per-handler error policies (ADR-0021, ADR-0022).
/// </summary>
/// <param name="fixture">The host fixture.</param>
[Collection(nameof(WorkflowCollection))]
public sealed class ErrorPolicyTests(WorkflowHostFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("business_value", "A transient failure that recovers is retried by the queue's policy and ends in one success, with no dead letter and no failure event.")]
    public async Task Sent_message_that_fails_twice_is_retried_and_succeeds()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .WhenSent(() => new ChargeCard(id, FailuresBeforeSuccess: 2))
            .ThenAttempts<ChargeCard>(3, m => m.CheckoutId == id)
            .ThenRetried<ChargeCard>(2, m => m.CheckoutId == id)
            .ThenNotDeadLettered<ChargeCard>()
            .ThenPublished<CardCharged>(e => e.CheckoutId == id && e.Attempts == 3)
            .ThenNotPublished<ChargeFailed>()
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "When retries run out the message is dead-lettered and the policy's failure event is seen, though the policy publishes it after the dead-letter record.")]
    public async Task Sent_message_that_always_fails_is_dead_lettered_and_its_failure_published()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .WhenSent(() => new ChargeCard(id, FailuresBeforeSuccess: int.MaxValue))
            .ThenAttempts<ChargeCard>(3, m => m.CheckoutId == id)
            .ThenDeadLettered<ChargeCard, StepFailedException>(m => m.CheckoutId == id)
            .ThenPublished<ChargeFailed>(e => e.CheckoutId == id && Is(e.Reason, "retries-exhausted"))
            .ThenNotPublished<CardCharged>()
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "A published message reaches its handler through the queue just like a sent one.")]
    public async Task Published_message_runs_through_its_queue()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .WhenPublished(() => new ChargeCard(id, FailuresBeforeSuccess: 1))
            .ThenRetried<ChargeCard>(1)
            .ThenPublished<CardCharged>(e => e.CheckoutId == id)
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "A handler with no policy of its own gets one attempt and is dead-lettered.")]
    public async Task Sent_message_with_no_policy_is_dead_lettered_after_one_attempt()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .WhenSent(() => new PrintLabel(id))
            .ThenAttempts<PrintLabel>(1)
            .ThenRetried<PrintLabel>(0)
            .ThenDeadLettered<PrintLabel>(m => m.CheckoutId == id)
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "A failure in a cascaded step still runs the step's full policy under When, and the policy's failure event is seen.")]
    public async Task Command_whose_cascaded_step_always_fails_runs_the_full_policy()
    {
        var id = Guid.NewGuid();

        await TestHarness.Setup(fixture.Host)
            .When(() => new StartCharge(id, FailuresBeforeSuccess: int.MaxValue))
            .ThenThrows<StepFailedException>()
            .ThenAttempts<ChargeCard>(3)
            .ThenDeadLettered<ChargeCard, StepFailedException>()
            .ThenPublished<ChargeFailed>(e => e.CheckoutId == id)
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "A scheduled retry ends the action instead of holding it until the tracking timeout, and playing it runs the retry.")]
    public async Task Scheduled_retry_is_asserted_and_played()
    {
        var id = Guid.NewGuid();
        var stopwatch = Stopwatch.StartNew();

        await TestHarness.Setup(fixture.Host)
            .WhenSent(() => new ReserveStock(id, FailuresBeforeSuccess: 1))
            .ThenAttempts<ReserveStock>(1)
            .ThenScheduled<ReserveStock>(m => m.CheckoutId == id, ReserveStockHandler.RetryDelay)
            .ThenNotDeadLettered<ReserveStock>()
            .ThenNotPublished<StockReserved>()
            .WhenScheduledMessagesPlayed()
            .ThenAttempts<ReserveStock>(1)
            .ThenPublished<StockReserved>(e => e.CheckoutId == id)
            .RunAsync(Ct);

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(8), $"took {stopwatch.Elapsed}, so the scheduled retry held the session open");
    }

    [Fact]
    [Trait("business_value", "A wrong attempt count fails with the count and the handler activity.")]
    public async Task Wrong_attempt_count_fails_with_the_activity()
    {
        var id = Guid.NewGuid();

        var failure = await FailsAsync(TestHarness.Setup(fixture.Host)
            .WhenSent(() => new ChargeCard(id, FailuresBeforeSuccess: 1))
            .ThenAttempts<ChargeCard>(1));

        Assert.Contains("step 2 ThenAttempts<ChargeCard>(1)", failure.Message, StringComparison.Ordinal);
        Assert.Contains("ran ChargeCard 2 times, expected 1 attempts", failure.Message, StringComparison.Ordinal);
        Assert.Contains("attempt 2: ChargeCard", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("business_value", "Expecting a dead letter that didn't happen fails and shows the handler activity.")]
    public async Task Missing_dead_letter_fails()
    {
        var id = Guid.NewGuid();

        var failure = await FailsAsync(TestHarness.Setup(fixture.Host)
            .WhenSent(() => new ChargeCard(id, FailuresBeforeSuccess: 0))
            .ThenDeadLettered<ChargeCard>());

        Assert.Contains("did not dead-letter ChargeCard", failure.Message, StringComparison.Ordinal);
        Assert.Contains("attempt 1: ChargeCard", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("business_value", "A dead letter caused by a different exception doesn't satisfy the typed assertion.")]
    public async Task Dead_letter_with_another_exception_fails()
    {
        var failure = await FailsAsync(TestHarness.Setup(fixture.Host)
            .WhenSent(() => new PrintLabel(Guid.NewGuid()))
            .ThenDeadLettered<PrintLabel, InvalidOperationException>());

        Assert.Contains("did not dead-letter PrintLabel because of InvalidOperationException", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("business_value", "An unexpected dead letter fails ThenNotDeadLettered.")]
    public async Task Unexpected_dead_letter_fails()
    {
        var failure = await FailsAsync(TestHarness.Setup(fixture.Host)
            .WhenSent(() => new PrintLabel(Guid.NewGuid()))
            .ThenNotDeadLettered<PrintLabel>());

        Assert.Contains("dead-lettered PrintLabel", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("business_value", "A message that was published fails ThenNotPublished, showing it.")]
    public async Task Unexpected_publish_fails()
    {
        var id = Guid.NewGuid();

        var failure = await FailsAsync(TestHarness.Setup(fixture.Host)
            .WhenSent(() => new ChargeCard(id, FailuresBeforeSuccess: 0))
            .ThenNotPublished<CardCharged>(e => e.CheckoutId == id));

        Assert.Contains("sent CardCharged matching the predicate", failure.Message, StringComparison.Ordinal);
        Assert.Contains(id.ToString(), failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("business_value", "The message WhenSent sends itself isn't counted as published by the action.")]
    public async Task Sent_message_itself_is_not_a_published_message()
    {
        await TestHarness.Setup(fixture.Host)
            .WhenSent(() => new ChargeCard(Guid.NewGuid(), FailuresBeforeSuccess: 0))
            .ThenNotPublished<ChargeCard>()
            .RunAsync(Ct);
    }

    [Fact]
    [Trait("business_value", "A failure event that never comes fails ThenPublished after a short wait, not after the tracking timeout.")]
    public async Task Missing_failure_event_after_a_dead_letter_fails_quickly()
    {
        var stopwatch = Stopwatch.StartNew();

        var failure = await FailsAsync(TestHarness.Setup(fixture.Host, o => o.TrackingTimeout = TimeSpan.FromSeconds(30))
            .WhenSent(() => new PrintLabel(Guid.NewGuid()))
            .ThenPublished<ChargeFailed>());

        Assert.Contains("did not send ChargeFailed", failure.Message, StringComparison.Ordinal);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(10), $"took {stopwatch.Elapsed}");
    }

    [Fact]
    [Trait("business_value", "A wrong scheduled delay fails and lists what was scheduled.")]
    public async Task Wrong_scheduled_delay_fails()
    {
        var failure = await FailsAsync(TestHarness.Setup(fixture.Host)
            .WhenSent(() => new ReserveStock(Guid.NewGuid(), FailuresBeforeSuccess: 1))
            .ThenScheduled<ReserveStock>(delay: TimeSpan.FromMinutes(5)));

        Assert.Contains("did not schedule ReserveStock with a delay of 00:05:00", failure.Message, StringComparison.Ordinal);
        Assert.Contains("ReserveStock in 01:00:00", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("business_value", "Playing scheduled messages when nothing was scheduled fails clearly.")]
    public async Task Playing_with_nothing_scheduled_fails()
    {
        var failure = await FailsAsync(TestHarness.Setup(fixture.Host)
            .WhenSent(() => new ChargeCard(Guid.NewGuid(), FailuresBeforeSuccess: 0))
            .WhenScheduledMessagesPlayed());

        Assert.Contains("step 2 WhenScheduledMessagesPlayed", failure.Message, StringComparison.Ordinal);
        Assert.Contains("scheduled no messages, so there is nothing to play", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("business_value", "Sending a message nothing handles is a setup bug and fails at once.")]
    public async Task Sending_a_message_with_no_route_fails()
    {
        var failure = await FailsAsync(TestHarness.Setup(fixture.Host)
            .WhenSent(() => new UnhandledCommand())
            .ThenAttempts<UnhandledCommand>(0));

        Assert.Contains("step 1 WhenSent(UnhandledCommand)", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("business_value", "WhenSent records failures instead of throwing, so ThenThrows has nothing to claim.")]
    public async Task ThenThrows_after_WhenSent_fails()
    {
        var failure = await FailsAsync(TestHarness.Setup(fixture.Host)
            .WhenSent(() => new PrintLabel(Guid.NewGuid()))
            .ThenThrows<StepFailedException>());

        Assert.Contains("threw nothing", failure.Message, StringComparison.Ordinal);
    }
}
