// -----------------------------------------------------------------------
// <copyright file="NotPublishedAssertionStep.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// Asserts that the most recent action sent no message of a type matching a predicate, using the tracked session's
/// <c>Sent</c> records, the same ones <c>ThenPublished</c> reads.
/// </summary>
/// <typeparam name="TMessage">The message type.</typeparam>
internal sealed class NotPublishedAssertionStep<TMessage> : IScenarioStep
{
    private readonly Func<TMessage, bool>? _predicate;

    /// <summary>
    /// Initializes a new instance of the <see cref="NotPublishedAssertionStep{TMessage}"/> class.
    /// </summary>
    /// <param name="predicate">Optional filter.</param>
    internal NotPublishedAssertionStep(Func<TMessage, bool>? predicate)
    {
        _predicate = predicate;
    }

    /// <inheritdoc/>
    public StepKind Kind => StepKind.Then;

    /// <inheritdoc/>
    public string Describe() => $"ThenNotPublished<{Failure.TypeName(typeof(TMessage))}>";

    /// <inheritdoc/>
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var sent = context.SentMessages(MessageActivity.Require(context));
        var matches = sent.OfType<TMessage>()
            .Where(m => _predicate is null || Predicates.Evaluate(context, () => _predicate(m)))
            .Cast<object>()
            .ToList();
        if (matches.Count > 0)
        {
            throw Failure.Create(
                context.CurrentStepLabel,
                $"{context.ActionLabel} sent {MessageActivity.Subject(typeof(TMessage), _predicate is not null)}.{Environment.NewLine}Matching messages:{Environment.NewLine}{PayloadFormatter.FormatMessages(context, matches)}");
        }

        return Task.CompletedTask;
    }
}
