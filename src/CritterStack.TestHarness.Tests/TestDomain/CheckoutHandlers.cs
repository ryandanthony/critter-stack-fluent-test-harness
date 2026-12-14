// -----------------------------------------------------------------------
// <copyright file="CheckoutHandlers.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

#pragma warning disable MA0048 // Handler classes are split per message so each chain gets its own policy.
#pragma warning disable SA1402 // Handler classes are split per message so each chain gets its own policy.
#pragma warning disable SA1649 // Handler classes are split per message so each chain gets its own policy.

using System.Collections.Concurrent;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace CritterStack.TestHarness.Tests.TestDomain;

/// <summary>The steps a <see cref="Checkout"/> waits for.</summary>
public static class CheckoutSteps
{
    /// <summary>Gets the step that waits for <see cref="PaymentReceived"/>.</summary>
    /// <value><c>awaiting-payment</c>.</value>
    public static string AwaitingPayment => "awaiting-payment";

    /// <summary>Gets the step that waits for <see cref="CheckoutShipped"/>.</summary>
    /// <value><c>awaiting-shipment</c>.</value>
    public static string AwaitingShipment => "awaiting-shipment";
}

/// <summary>Counts handler attempts per checkout id, so a step can fail a set number of times.</summary>
public static class StepAttempts
{
    private static readonly ConcurrentDictionary<(string, Guid), int> Attempts = new();

    /// <summary>Counts an attempt and returns its number, starting at 1.</summary>
    /// <param name="step">The step name.</param>
    /// <param name="id">The checkout id.</param>
    /// <returns>The attempt number.</returns>
    public static int Next(string step, Guid id) => Attempts.AddOrUpdate((step, id), 1, static (_, n) => n + 1);
}

/// <summary>
/// Handles <see cref="ChargeCard"/>. Policy: retry twice with a short cooldown, then move to the error queue and
/// publish <see cref="ChargeFailed"/> with reason <c>retries-exhausted</c>.
/// </summary>
public static class ChargeCardHandler
{
    /// <summary>Gets the cooldowns between attempts: three attempts in all.</summary>
    /// <value>Two short delays.</value>
    public static IReadOnlyList<TimeSpan> Cooldowns { get; } = [TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(10)];

    /// <summary>Sets the chain's error policy.</summary>
    /// <param name="chain">The handler chain.</param>
    public static void Configure(HandlerChain chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        chain.OnException<StepFailedException>()
            .RetryWithCooldown([.. Cooldowns])
            .Then.MoveToErrorQueue()
            .And(
                async (_, lifecycle, _) =>
                {
                    if (lifecycle.Envelope?.Message is ChargeCard failed)
                    {
                        await lifecycle.PublishAsync(new ChargeFailed(failed.CheckoutId, "retries-exhausted")).ConfigureAwait(false);
                    }
                },
                "publish ChargeFailed");
    }

    /// <summary>Fails until the attempt count passes <see cref="ChargeCard.FailuresBeforeSuccess"/>.</summary>
    /// <param name="command">The step.</param>
    /// <returns>The success event.</returns>
    public static CardCharged Handle(ChargeCard command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var attempt = StepAttempts.Next(nameof(ChargeCard), command.CheckoutId);
        return attempt <= command.FailuresBeforeSuccess
            ? throw new StepFailedException($"charge {command.CheckoutId} failed on attempt {attempt}")
            : new CardCharged(command.CheckoutId, attempt);
    }
}

/// <summary>
/// Handles <see cref="ReserveStock"/>. Policy: schedule one retry an hour later, then move to the error queue.
/// </summary>
public static class ReserveStockHandler
{
    /// <summary>Gets how long the scheduled retry waits.</summary>
    /// <value>One hour, so tests play it rather than wait.</value>
    public static TimeSpan RetryDelay { get; } = TimeSpan.FromHours(1);

    /// <summary>Sets the chain's error policy.</summary>
    /// <param name="chain">The handler chain.</param>
    public static void Configure(HandlerChain chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        chain.OnException<StepFailedException>()
            .ScheduleRetry(RetryDelay)
            .Then.MoveToErrorQueue();
    }

    /// <summary>Fails until the attempt count passes <see cref="ReserveStock.FailuresBeforeSuccess"/>.</summary>
    /// <param name="command">The step.</param>
    /// <returns>The success event.</returns>
    public static StockReserved Handle(ReserveStock command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var attempt = StepAttempts.Next(nameof(ReserveStock), command.CheckoutId);
        return attempt <= command.FailuresBeforeSuccess
            ? throw new StepFailedException($"reserve {command.CheckoutId} failed on attempt {attempt}")
            : new StockReserved(command.CheckoutId);
    }
}

/// <summary>Handles <see cref="PrintLabel"/>, with no error policy of its own. Always throws.</summary>
public static class PrintLabelHandler
{
    /// <summary>Always throws.</summary>
    /// <param name="command">The step.</param>
    public static void Handle(PrintLabel command) =>
        throw new StepFailedException($"label for {command?.CheckoutId} failed");
}

/// <summary>Handles the commands that start steps, and receives the outcomes so they are routed and tracked.</summary>
public static class CheckoutStepHandlers
{
    /// <summary>Cascades the step onto its local queue.</summary>
    /// <param name="command">The command.</param>
    /// <returns>The step.</returns>
    public static ChargeCard Handle(StartCharge command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return new ChargeCard(command.CheckoutId, command.FailuresBeforeSuccess);
    }

    /// <summary>Receives the outcome.</summary>
    /// <param name="message">The message.</param>
    public static void Handle(CardCharged message) => ArgumentNullException.ThrowIfNull(message);

    /// <summary>Receives the outcome.</summary>
    /// <param name="message">The message.</param>
    public static void Handle(ChargeFailed message) => ArgumentNullException.ThrowIfNull(message);

    /// <summary>Receives the outcome.</summary>
    /// <param name="message">The message.</param>
    public static void Handle(StockReserved message) => ArgumentNullException.ThrowIfNull(message);

    /// <summary>Receives the saga's request.</summary>
    /// <param name="message">The message.</param>
    public static void Handle(RequestPayment message) => ArgumentNullException.ThrowIfNull(message);

    /// <summary>Receives the saga's request.</summary>
    /// <param name="message">The message.</param>
    public static void Handle(RequestShipment message) => ArgumentNullException.ThrowIfNull(message);

    /// <summary>Receives the outcome.</summary>
    /// <param name="message">The message.</param>
    public static void Handle(CheckoutCompleted message) => ArgumentNullException.ThrowIfNull(message);

    /// <summary>Receives the outcome.</summary>
    /// <param name="message">The message.</param>
    public static void Handle(CheckoutFailed message) => ArgumentNullException.ThrowIfNull(message);
}
