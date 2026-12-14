// -----------------------------------------------------------------------
// <copyright file="TrackedActivity.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using Wolverine.Runtime;
using Wolverine.Tracking;

namespace CritterStack.TestHarness.Internal;

/// <summary>
/// Runs an action under Wolverine tracking with the harness's <see cref="ActivityCondition"/> (ADR-0022). The session
/// throws neither on its own timeout nor on handler exceptions it recorded, so the session is always returned: the
/// caller asks <see cref="TrackedResult.TimedOut"/>, which is true only when something was still in flight, and
/// <see cref="TrackedResult.HandlerFailure"/>. An exception from the action itself (an inline handler) still throws.
/// </summary>
internal static class TrackedActivity
{
    /// <summary>How long to wait, after the activity settled with a failure, for a message a <c>ThenPublished</c>
    /// expects.</summary>
    internal static readonly TimeSpan ExpectedMessageGrace = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan NudgeInterval = TimeSpan.FromMilliseconds(20);

    /// <summary>
    /// Runs <paramref name="action"/> under tracking and waits for its activity to settle.
    /// </summary>
    /// <param name="context">The scenario context.</param>
    /// <param name="expected">Message types the action's <c>ThenPublished</c> steps expect.</param>
    /// <param name="action">The action.</param>
    /// <returns>The tracked session and whether it timed out with work still in flight.</returns>
    internal static async Task<TrackedResult> RunAsync(
        ScenarioContext context,
        IReadOnlySet<Type> expected,
        Func<IMessageContext, Task> action)
    {
        var condition = new ActivityCondition(expected, ExpectedMessageGrace);
        var tracking = context.Host
            .TrackActivity(context.Options.TrackingTimeout)
            .WaitForCondition(condition)
            .DoNotAssertOnTimeout()
            .DoNotAssertOnExceptionsDetected();
        if (context.Options.IncludeExternalMessages)
        {
            tracking = tracking.IncludeExternalTransports();
        }

        var runtime = context.Host.Services.GetRequiredService<IWolverineRuntime>();
        using var stop = new CancellationTokenSource();
        var nudger = NudgeAsync(runtime, condition, stop.Token);
        try
        {
            var session = await tracking.ExecuteAndWaitAsync(action).ConfigureAwait(false);
            return new TrackedResult(session, session.Status == TrackingStatus.TimedOut && !condition.IsSettled, condition.RequeuedAt());
        }
        finally
        {
            await stop.CancelAsync().ConfigureAwait(false);
            await nudger.ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Records a marker whenever a re-check of the condition would pass but no record has arrived to trigger one.
    /// </summary>
    private static async Task NudgeAsync(IWolverineRuntime runtime, ActivityCondition condition, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(NudgeInterval, cancellationToken).ConfigureAwait(false);
                if (condition.NeedsNudge(TimeProvider.System.GetUtcNow()))
                {
                    runtime.MessageTracking.NoRoutesFor(new Envelope(new ActivityCondition.SettleMarker(Guid.NewGuid())));
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The tracked action is over.
        }
    }
}
