// -----------------------------------------------------------------------
// <copyright file="WorkflowCollection.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace CritterStack.TestHarness.Tests.Infrastructure;

/// <summary>
/// Tests that share the host with durable local queues, error policies and the checkout saga.
/// </summary>
[CollectionDefinition(nameof(WorkflowCollection))]
public sealed class WorkflowCollection : ICollectionFixture<WorkflowHostFixture>
{
}
