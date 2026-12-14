// -----------------------------------------------------------------------
// <copyright file="ScheduledAssertionStep.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// Asserts that the most recent action scheduled a message for later: a scheduled send, a saga timeout or a
/// <c>ScheduleRetry</c>, optionally with a given delay (ADR-0022).
/// </summary>
/// <typeparam name="TMessage">The message type.</typeparam>
internal sealed class ScheduledAssertionStep<TMessage> : IScenarioStep
{
    private readonly Func<TMessage, bool>? _predicate;
    private readonly TimeSpan? _delay;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScheduledAssertionStep{TMessage}"/> class.
    /// </summary>
    /// <param name="predicate">Optional filter.</param>
    /// <param name="delay">The expected delay, or null for any.</param>
    internal ScheduledAssertionStep(Func<TMessage, bool>? predicate, TimeSpan? delay)
    {
        _predicate = predicate;
        _delay = delay;
    }

    /// <inheritdoc/>
    public StepKind Kind => StepKind.Then;

    /// <inheritdoc/>
    public string Describe() => $"ThenScheduled<{Failure.TypeName(typeof(TMessage))}>";

    /// <inheritdoc/>
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var session = MessageActivity.Require(context);
        var scheduled = ScheduledRecords.Of(session);
        var matches = scheduled.Where(r => MessageActivity.Matches(context, r, _predicate)).ToList();
        var found = _delay is not { } delay
            ? matches.Count > 0
            : matches.Exists(r => ScheduledRecords.DelayOf(r.Envelope!, context.RequeuedAt) is { } actual && (actual - delay).Duration() <= ScheduledRecords.DelayTolerance);

        if (!found)
        {
            var subject = MessageActivity.Subject(typeof(TMessage), _predicate is not null) + (_delay is null ? string.Empty : $" with a delay of {_delay}");
            var lines = scheduled.Count == 0
                ? "  (nothing scheduled)"
                : string.Join(
                    Environment.NewLine,
                    scheduled.Select(r => $"  {Failure.TypeName(r.Message!.GetType())} in {ScheduledRecords.Describe(ScheduledRecords.DelayOf(r.Envelope!, context.RequeuedAt))} {PayloadFormatter.Json(context, r.Message)}"));
            throw Failure.Create(
                context.CurrentStepLabel,
                $"{context.ActionLabel} did not schedule {subject}.{Environment.NewLine}Scheduled messages:{Environment.NewLine}{lines}");
        }

        return Task.CompletedTask;
    }
}
