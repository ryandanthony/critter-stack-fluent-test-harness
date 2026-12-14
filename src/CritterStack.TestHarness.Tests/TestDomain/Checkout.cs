// -----------------------------------------------------------------------
// <copyright file="Checkout.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Wolverine;

namespace CritterStack.TestHarness.Tests.TestDomain;

/// <summary>
/// A small Marten-persisted saga: it waits for payment, then for shipment, and gives up when its timeout fires first.
/// Messages for a step it isn't waiting for change nothing; messages for a saga that doesn't exist hit <c>NotFound</c>.
/// </summary>
public sealed class Checkout : Saga
{
    /// <summary>Gets how long a checkout may take before its timeout fires.</summary>
    /// <value>Fifteen minutes.</value>
    public static TimeSpan Timeout { get; } = TimeSpan.FromMinutes(15);

    /// <summary>Gets or sets the saga id.</summary>
    /// <value>The checkout id.</value>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the step the saga is waiting for.</summary>
    /// <value>The current step.</value>
    public string Step { get; set; } = CheckoutSteps.AwaitingPayment;

    /// <summary>Starts the saga, asks for payment and schedules the timeout.</summary>
    /// <param name="command">The starting command.</param>
    /// <returns>The new saga, the payment request and the timeout.</returns>
    public static (Checkout saga, RequestPayment request, CheckoutTimedOut timeout) Start(PlaceCheckout command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return (new Checkout { Id = command.CheckoutId }, new RequestPayment(command.CheckoutId), new CheckoutTimedOut(command.CheckoutId));
    }

    /// <summary>Moves on to shipment, if the saga is waiting for payment.</summary>
    /// <param name="message">The payment.</param>
    /// <returns>The shipment request, or null when the saga isn't waiting for payment.</returns>
    public RequestShipment? Handle(PaymentReceived message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!string.Equals(Step, CheckoutSteps.AwaitingPayment, StringComparison.Ordinal))
        {
            return null;
        }

        Step = CheckoutSteps.AwaitingShipment;
        return new RequestShipment(Id);
    }

    /// <summary>Completes the saga, if it is waiting for shipment.</summary>
    /// <param name="message">The shipment.</param>
    /// <returns>The success outcome, or null when the saga isn't waiting for shipment.</returns>
    public CheckoutCompleted? Handle(CheckoutShipped message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!string.Equals(Step, CheckoutSteps.AwaitingShipment, StringComparison.Ordinal))
        {
            return null;
        }

        MarkCompleted();
        return new CheckoutCompleted(Id);
    }

    /// <summary>Gives up: publishes the failure and completes.</summary>
    /// <param name="message">The timeout.</param>
    /// <returns>The failure outcome.</returns>
    public CheckoutFailed Handle(CheckoutTimedOut message)
    {
        ArgumentNullException.ThrowIfNull(message);
        MarkCompleted();
        return new CheckoutFailed(Id, "timeout");
    }

    /// <summary>A payment for a checkout that doesn't exist (finished or never started) is dropped.</summary>
    /// <param name="message">The payment.</param>
    public static void NotFound(PaymentReceived message) => ArgumentNullException.ThrowIfNull(message);

    /// <summary>A shipment for a checkout that doesn't exist is dropped.</summary>
    /// <param name="message">The shipment.</param>
    public static void NotFound(CheckoutShipped message) => ArgumentNullException.ThrowIfNull(message);

    /// <summary>A timeout for a checkout that already finished is dropped.</summary>
    /// <param name="message">The timeout.</param>
    public static void NotFound(CheckoutTimedOut message) => ArgumentNullException.ThrowIfNull(message);
}
