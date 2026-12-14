// -----------------------------------------------------------------------
// <copyright file="IExpectsMessage.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// A Then that expects the action before it to have sent a message of some type (<c>ThenPublished</c>).
/// </summary>
internal interface IExpectsMessage : IScenarioStep
{
    /// <summary>Gets the expected message type.</summary>
    /// <value>The type, or null when the step expects nothing.</value>
    Type? Expected { get; }
}
