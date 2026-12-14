// -----------------------------------------------------------------------
// <copyright file="IStoreStep.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// A step that reads or writes documents in one Marten store, so the store joins the scenario's sync set.
/// </summary>
internal interface IStoreStep : IScenarioStep
{
    /// <summary>Gets the store the step uses.</summary>
    /// <value>The store.</value>
    StoreRef Store { get; }
}
