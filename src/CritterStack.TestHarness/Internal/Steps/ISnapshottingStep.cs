// -----------------------------------------------------------------------
// <copyright file="ISnapshottingStep.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// A tracked action whose appended-event assertions need stream versions taken just before it runs: <c>When</c>,
/// <c>WhenHttp</c>, <c>WhenSent</c>, <c>WhenPublished</c> and <c>WhenScheduledMessagesPlayed</c>.
/// </summary>
internal interface ISnapshottingStep : IActionStep
{
    /// <summary>
    /// Gets the stream ids to snapshot before running, filled in by the runner from the assertions that follow.
    /// </summary>
    /// <value>The stream ids.</value>
    HashSet<StreamAddress> SnapshotIds { get; }

    /// <summary>
    /// Gets the message types the <c>ThenPublished</c> steps after this action expect, filled in by the runner, so the
    /// tracked session can wait for one that an error policy publishes after its dead-letter record (ADR-0022).
    /// </summary>
    /// <value>The expected message types.</value>
    HashSet<Type> ExpectedMessages { get; }
}
