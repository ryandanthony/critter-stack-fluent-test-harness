// -----------------------------------------------------------------------
// <copyright file="WhenCommandStep.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Wolverine;

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// Invokes a command under Wolverine tracking, after syncing projections and snapshotting the versions of the
/// streams that later appended-event assertions read.
/// </summary>
internal sealed class WhenCommandStep : ISnapshottingStep
{
    private readonly Func<object> _command;
    private string? _commandName;

    /// <summary>
    /// Initializes a new instance of the <see cref="WhenCommandStep"/> class.
    /// </summary>
    /// <param name="command">Builds the command.</param>
    internal WhenCommandStep(Func<object> command)
    {
        _command = command;
    }

    /// <inheritdoc/>
    public HashSet<StreamAddress> SnapshotIds { get; } = [];

    /// <inheritdoc/>
    public HashSet<Type> ExpectedMessages { get; } = [];

    /// <inheritdoc/>
    public StepKind Kind => StepKind.Action;

    /// <inheritdoc/>
    public string Describe() => _commandName is null ? "When" : $"When({_commandName})";

    /// <inheritdoc/>
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var command = ActionMessage.Build(context, _command, "command");
        _commandName = Failure.TypeName(command.GetType());
        context.Relabel(this);
        context.BeginAction(context.CurrentStepLabel);

        await ProjectionSyncRunner.SyncIfDirtyAsync(context, cancellationToken).ConfigureAwait(false);
        await StreamSnapshots.TakeAsync(context, SnapshotIds, cancellationToken).ConfigureAwait(false);

        var tenantId = context.TenantId;
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var result = await TrackedActivity.RunAsync(
                context,
                ExpectedMessages,
                c => tenantId is null
                    ? c.InvokeAsync(command, cancellationToken)
                    : c.InvokeForTenantAsync(tenantId, command, cancellationToken)).ConfigureAwait(false);
            context.TrackedSession = result.Session;
            context.RequeuedAt = result.RequeuedAt;
            context.ActionException = result.HandlerFailure;
            if (context.ActionException is null && result.TimedOut)
            {
                throw Failure.Create(context.CurrentStepLabel, ExceptionClassifier.TrackingTimeoutReason(command.GetType(), context.Options.TrackingTimeout));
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
            var reason = ExceptionClassifier.InfrastructureReason(ex, command.GetType(), context.Options.TrackingTimeout, stopwatch.Elapsed);
            if (reason is not null)
            {
                throw Failure.Create(context.CurrentStepLabel, reason, ex);
            }

            context.ActionException = ExceptionClassifier.HandlerException(ex);
        }
        finally
        {
            context.ProjectionsDirty = true;
        }
    }
}
