// -----------------------------------------------------------------------
// <copyright file="WhenScheduledMessagesPlayedStep.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Wolverine.Tracking;

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// Plays the messages the previous action scheduled, now, with Wolverine's <c>PlayScheduledMessagesAsync</c>: a
/// message for a local queue is invoked inline, any other is sent to its endpoint. The replay's tracked session
/// becomes the action the following Thens read (ADR-0022). Like <c>When</c>, a handler exception is captured for
/// <c>ThenThrows</c>, and failures in cascaded messages are captured as an <see cref="AggregateException"/>.
/// </summary>
internal sealed class WhenScheduledMessagesPlayedStep : ISnapshottingStep
{
    /// <inheritdoc/>
    public HashSet<StreamAddress> SnapshotIds { get; } = [];

    /// <inheritdoc/>
    public HashSet<Type> ExpectedMessages { get; } = [];

    /// <inheritdoc/>
    public StepKind Kind => StepKind.Action;

    /// <inheritdoc/>
    public string Describe() => "WhenScheduledMessagesPlayed";

    /// <inheritdoc/>
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var previousLabel = context.ActionLabel;
        var previous = context.TrackedSession
            ?? throw Failure.Create(
                context.CurrentStepLabel,
                $"{previousLabel} has no tracked session to play scheduled messages from (it threw, or it was a WhenQuery)",
                context.ActionException);

        var scheduled = ScheduledRecords.Of(previous).Select(r => r.Message).OfType<object>().ToList();
        if (scheduled.Count == 0)
        {
            throw Failure.Create(context.CurrentStepLabel, $"{previousLabel} scheduled no messages, so there is nothing to play");
        }

        context.BeginAction($"{context.CurrentStepLabel} ({string.Join(", ", scheduled.Select(m => Failure.TypeName(m.GetType())).Distinct(StringComparer.Ordinal))})");

        await ProjectionSyncRunner.SyncIfDirtyAsync(context, cancellationToken).ConfigureAwait(false);
        await StreamSnapshots.TakeAsync(context, SnapshotIds, cancellationToken).ConfigureAwait(false);

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var session = await previous.PlayScheduledMessagesAsync(context.Options.TrackingTimeout).ConfigureAwait(false);
            context.TrackedSession = session;
            context.ActionException = session.AllExceptions() is { Count: > 0 } exceptions ? new AggregateException(exceptions) : null;
            if (context.ActionException is null && session.Status == TrackingStatus.TimedOut)
            {
                throw Failure.Create(context.CurrentStepLabel, $"Wolverine tracking timed out after {context.Options.TrackingTimeout} (TrackingTimeout) playing the scheduled messages and their cascades");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HarnessAssertionException)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (ExceptionClassifier.IsTrackingTimeout(ex, context.Options.TrackingTimeout, stopwatch.Elapsed))
            {
                throw Failure.Create(context.CurrentStepLabel, $"Wolverine tracking timed out after {context.Options.TrackingTimeout} (TrackingTimeout) playing the scheduled messages and their cascades", ex);
            }

            context.ActionException = ExceptionClassifier.HandlerException(ex);
        }
        finally
        {
            context.ProjectionsDirty = true;
        }
    }
}
