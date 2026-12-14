// -----------------------------------------------------------------------
// <copyright file="CheckoutMessages.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

#pragma warning disable MA0048 // Small related records are kept together in the test domain.
#pragma warning disable SA1402 // Small related records are kept together in the test domain.
#pragma warning disable SA1649 // Small related records are kept together in the test domain.

using Wolverine;

namespace CritterStack.TestHarness.Tests.TestDomain;

/// <summary>
/// A step whose handler fails <paramref name="FailuresBeforeSuccess"/> times, then succeeds. Its policy retries with a
/// cooldown, then moves it to the error queue and publishes <see cref="ChargeFailed"/>.
/// </summary>
/// <param name="CheckoutId">The checkout id, also the attempt counter's key.</param>
/// <param name="FailuresBeforeSuccess">How many attempts throw before one succeeds.</param>
public sealed record ChargeCard(Guid CheckoutId, int FailuresBeforeSuccess);

/// <summary>Cascaded by <see cref="ChargeCard"/> when it succeeds.</summary>
/// <param name="CheckoutId">The checkout id.</param>
/// <param name="Attempts">The attempt that succeeded.</param>
public sealed record CardCharged(Guid CheckoutId, int Attempts);

/// <summary>Published by <see cref="ChargeCard"/>'s error policy when its retries run out.</summary>
/// <param name="CheckoutId">The checkout id.</param>
/// <param name="Reason">Why it failed, for example <c>retries-exhausted</c>.</param>
public sealed record ChargeFailed(Guid CheckoutId, string Reason);

/// <summary>A command that cascades a <see cref="ChargeCard"/> onto its local queue.</summary>
/// <param name="CheckoutId">The checkout id.</param>
/// <param name="FailuresBeforeSuccess">Passed on to the step.</param>
public sealed record StartCharge(Guid CheckoutId, int FailuresBeforeSuccess);

/// <summary>
/// A step whose handler fails <paramref name="FailuresBeforeSuccess"/> times, then succeeds. Its policy schedules a
/// retry an hour later, so a scenario plays it instead of waiting.
/// </summary>
/// <param name="CheckoutId">The checkout id, also the attempt counter's key.</param>
/// <param name="FailuresBeforeSuccess">How many attempts throw before one succeeds.</param>
public sealed record ReserveStock(Guid CheckoutId, int FailuresBeforeSuccess);

/// <summary>Cascaded by <see cref="ReserveStock"/> when it succeeds.</summary>
/// <param name="CheckoutId">The checkout id.</param>
public sealed record StockReserved(Guid CheckoutId);

/// <summary>A step with no error policy of its own, whose handler always throws.</summary>
/// <param name="CheckoutId">The checkout id.</param>
public sealed record PrintLabel(Guid CheckoutId);

/// <summary>Starts a <see cref="Checkout"/> saga.</summary>
/// <param name="CheckoutId">The saga id.</param>
public sealed record PlaceCheckout(Guid CheckoutId);

/// <summary>Sent by the saga when it starts.</summary>
/// <param name="CheckoutId">The saga id.</param>
public sealed record RequestPayment(Guid CheckoutId);

/// <summary>Moves the saga from awaiting payment to awaiting shipment.</summary>
/// <param name="CheckoutId">The saga id.</param>
public sealed record PaymentReceived(Guid CheckoutId);

/// <summary>Sent by the saga once payment is received.</summary>
/// <param name="CheckoutId">The saga id.</param>
public sealed record RequestShipment(Guid CheckoutId);

/// <summary>Completes the saga when it is awaiting shipment.</summary>
/// <param name="CheckoutId">The saga id.</param>
public sealed record CheckoutShipped(Guid CheckoutId);

/// <summary>Published when the saga completes successfully.</summary>
/// <param name="CheckoutId">The saga id.</param>
public sealed record CheckoutCompleted(Guid CheckoutId);

/// <summary>Published when the saga gives up.</summary>
/// <param name="CheckoutId">The saga id.</param>
/// <param name="Reason">Why, for example <c>timeout</c>.</param>
public sealed record CheckoutFailed(Guid CheckoutId, string Reason);

/// <summary>The saga's timeout, scheduled when it starts.</summary>
/// <param name="CheckoutId">The saga id.</param>
public sealed record CheckoutTimedOut(Guid CheckoutId) : TimeoutMessage(Checkout.Timeout);
