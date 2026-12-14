// -----------------------------------------------------------------------
// <copyright file="TrackedResult.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Wolverine.Tracking;

namespace CritterStack.TestHarness.Internal;

/// <summary>
/// The outcome of <see cref="TrackedActivity.RunAsync"/>.
/// </summary>
/// <param name="Session">The tracked session.</param>
/// <param name="TimedOut">True when the session timed out with work still in flight.</param>
/// <param name="RequeuedAt">When each requeued envelope was last requeued.</param>
internal sealed record TrackedResult(ITrackedSession Session, bool TimedOut, IReadOnlyDictionary<Guid, DateTimeOffset> RequeuedAt)
{
    /// <summary>
    /// Gets the handler exceptions the session recorded, as Wolverine itself would throw them by default: an
    /// <see cref="AggregateException"/> of every one. <c>When</c> and <c>WhenHttp</c> capture it for <c>ThenThrows</c>
    /// and keep the session, so the message assertions still work after a cascaded failure.
    /// </summary>
    /// <value>The exception, or null when no handler failed.</value>
    internal AggregateException? HandlerFailure =>
        Session.AllExceptions() is { Count: > 0 } exceptions ? new AggregateException(exceptions) : null;
}
