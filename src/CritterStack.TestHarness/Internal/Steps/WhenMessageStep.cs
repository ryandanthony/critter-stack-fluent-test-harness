// -----------------------------------------------------------------------
// <copyright file="WhenMessageStep.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Wolverine;

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// Sends or publishes a message to its routed endpoint under Wolverine tracking, so the handler runs from its queue
/// with its full error policy (ADR-0021). Handler failures are recorded for the retry and dead-letter assertions, not
/// thrown, and nothing is left for <c>ThenThrows</c> to claim.
/// </summary>
internal sealed class WhenMessageStep : ISnapshottingStep
{
    private readonly Func<object> _message;
    private readonly bool _publish;
    private string? _messageName;

    /// <summary>
    /// Initializes a new instance of the <see cref="WhenMessageStep"/> class.
    /// </summary>
    /// <param name="message">Builds the message.</param>
    /// <param name="publish">True for <c>PublishAsync</c>, false for <c>SendAsync</c>.</param>
    internal WhenMessageStep(Func<object> message, bool publish)
    {
        _message = message;
        _publish = publish;
    }

    /// <inheritdoc/>
    public HashSet<StreamAddress> SnapshotIds { get; } = [];

    /// <inheritdoc/>
    public HashSet<Type> ExpectedMessages { get; } = [];

    /// <inheritdoc/>
    public StepKind Kind => StepKind.Action;

    private string Verb => _publish ? "WhenPublished" : "WhenSent";

    /// <inheritdoc/>
    public string Describe() => _messageName is null ? Verb : $"{Verb}({_messageName})";

    /// <inheritdoc/>
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var message = ActionMessage.Build(context, _message, "message");
        _messageName = Failure.TypeName(message.GetType());
        context.Relabel(this);
        context.BeginAction(context.CurrentStepLabel);

        await ProjectionSyncRunner.SyncIfDirtyAsync(context, cancellationToken).ConfigureAwait(false);
        await StreamSnapshots.TakeAsync(context, SnapshotIds, cancellationToken).ConfigureAwait(false);

        var options = context.TenantId is null ? null : new DeliveryOptions { TenantId = context.TenantId };
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var result = await TrackedActivity.RunAsync(
                context,
                ExpectedMessages,
                c => (_publish ? c.PublishAsync(message, options) : c.SendAsync(message, options)).AsTask()).ConfigureAwait(false);
            if (result.TimedOut)
            {
                throw Failure.Create(context.CurrentStepLabel, ExceptionClassifier.TrackingTimeoutReason(message.GetType(), context.Options.TrackingTimeout));
            }

            if (result.Session.NoRoutes.MessagesOf<object>().Any(m => ReferenceEquals(m, message)))
            {
                throw Failure.Create(context.CurrentStepLabel, $"Wolverine has no route for {_messageName}, so nothing received it. Register a handler for it, or route it to an endpoint.");
            }

            context.TrackedSession = result.Session;
            context.RequeuedAt = result.RequeuedAt;
            context.SentByAction = message;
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
            var reason = ExceptionClassifier.InfrastructureReason(ex, message.GetType(), context.Options.TrackingTimeout, stopwatch.Elapsed)
                ?? $"{(_publish ? "publishing" : "sending")} {_messageName} threw {ExceptionClassifier.Describe(ex)}";
            throw Failure.Create(context.CurrentStepLabel, reason, ex);
        }
        finally
        {
            context.ProjectionsDirty = true;
        }
    }
}
