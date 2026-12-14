// -----------------------------------------------------------------------
// <copyright file="AttemptsAssertionStep.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Wolverine.Tracking;

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// Asserts how many times handlers ran for a message type during the most recent action (<c>ThenAttempts</c>), or how
/// many of those runs were retries (<c>ThenRetried</c>), counted from the tracked session's <c>ExecutionStarted</c>
/// records (ADR-0022).
/// </summary>
/// <typeparam name="TMessage">The message type.</typeparam>
internal sealed class AttemptsAssertionStep<TMessage> : IScenarioStep
{
    private readonly int _expected;
    private readonly bool _retries;
    private readonly Func<TMessage, bool>? _predicate;

    /// <summary>
    /// Initializes a new instance of the <see cref="AttemptsAssertionStep{TMessage}"/> class.
    /// </summary>
    /// <param name="expected">The expected count.</param>
    /// <param name="retries">True to count retries (attempts after the first, per envelope); false for attempts.</param>
    /// <param name="predicate">Optional filter.</param>
    internal AttemptsAssertionStep(int expected, bool retries, Func<TMessage, bool>? predicate)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(expected);
        _expected = expected;
        _retries = retries;
        _predicate = predicate;
    }

    /// <inheritdoc/>
    public StepKind Kind => StepKind.Then;

    private string Name => _retries ? "ThenRetried" : "ThenAttempts";

    /// <inheritdoc/>
    public string Describe() => $"{Name}<{Failure.TypeName(typeof(TMessage))}>({_expected})";

    /// <inheritdoc/>
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var session = MessageActivity.Require(context);
        var starts = MessageActivity.Matching(context, session, MessageEventType.ExecutionStarted, _predicate);
        var actual = _retries
            ? starts.GroupBy(r => r.Envelope!.Id).Sum(g => g.Count() - 1)
            : starts.Count;

        if (actual != _expected)
        {
            var noun = _retries ? "retried" : "ran";
            var unit = _retries ? "retries" : "attempts";
            throw Failure.Create(
                context.CurrentStepLabel,
                $"{context.ActionLabel} {noun} {MessageActivity.Subject(typeof(TMessage), _predicate is not null)} {actual} times, expected {_expected} {unit}.{Environment.NewLine}Handler activity:{Environment.NewLine}{MessageActivity.Format(context, session)}");
        }

        return Task.CompletedTask;
    }
}
