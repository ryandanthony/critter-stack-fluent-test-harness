// -----------------------------------------------------------------------
// <copyright file="WorkflowHostFixture.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using CritterStack.TestHarness.Tests.TestDomain;
using Wolverine;

namespace CritterStack.TestHarness.Tests.Infrastructure;

/// <summary>
/// A host for error policies and sagas: durable local queues (so cascaded and sent messages run through their real
/// endpoints, where the full error policy applies), the checkout step handlers with their per-chain policies, and the
/// Marten-persisted <see cref="Checkout"/> saga. No async daemon.
/// </summary>
/// <param name="postgres">The shared container.</param>
public sealed class WorkflowHostFixture(PostgresContainerFixture postgres) : HarnessHostFixture(postgres)
{
    /// <inheritdoc/>
    protected override string SchemaName => "harness_workflow";

    /// <inheritdoc/>
    protected override bool RunDaemon => false;

    /// <inheritdoc/>
    protected override IReadOnlyList<Type> HandlerTypes =>
    [
        typeof(WidgetHandlers),
        typeof(Checkout),
        typeof(ChargeCardHandler),
        typeof(ReserveStockHandler),
        typeof(PrintLabelHandler),
        typeof(CheckoutStepHandlers),
    ];

    /// <inheritdoc/>
    protected override void ConfigureWolverine(WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Policies.UseDurableLocalQueues();
        options.Durability.Mode = DurabilityMode.Solo;
    }
}
