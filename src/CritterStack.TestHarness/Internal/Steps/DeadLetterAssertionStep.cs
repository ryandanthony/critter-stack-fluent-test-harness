// -----------------------------------------------------------------------
// <copyright file="DeadLetterAssertionStep.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using Wolverine.Persistence.Durability;
using Wolverine.Runtime;
using Wolverine.Tracking;

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// Asserts that the most recent action moved a message to the error queue (<c>ThenDeadLettered</c>), or that it didn't
/// (<c>ThenNotDeadLettered</c>). A dead letter must be in the tracked session's <c>MovedToErrorQueue</c> records and,
/// when the host has durable message storage, in Wolverine's dead-letter storage (ADR-0022).
/// </summary>
/// <typeparam name="TMessage">The message type.</typeparam>
/// <typeparam name="TException">The exception that must have caused it; <see cref="Exception"/> for any.</typeparam>
internal sealed class DeadLetterAssertionStep<TMessage, TException> : IScenarioStep
    where TException : Exception
{
    private readonly bool _expectDeadLetter;
    private readonly Func<TMessage, bool>? _predicate;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeadLetterAssertionStep{TMessage, TException}"/> class.
    /// </summary>
    /// <param name="expectDeadLetter">True for <c>ThenDeadLettered</c>, false for <c>ThenNotDeadLettered</c>.</param>
    /// <param name="predicate">Optional filter.</param>
    internal DeadLetterAssertionStep(bool expectDeadLetter, Func<TMessage, bool>? predicate)
    {
        _expectDeadLetter = expectDeadLetter;
        _predicate = predicate;
    }

    /// <inheritdoc/>
    public StepKind Kind => StepKind.Then;

    private static bool AnyException => typeof(TException) == typeof(Exception);

    /// <inheritdoc/>
    public string Describe()
    {
        var message = Failure.TypeName(typeof(TMessage));
        if (!_expectDeadLetter)
        {
            return $"ThenNotDeadLettered<{message}>";
        }

        return AnyException ? $"ThenDeadLettered<{message}>" : $"ThenDeadLettered<{message}, {Failure.TypeName(typeof(TException))}>";
    }

    /// <inheritdoc/>
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var session = MessageActivity.Require(context);
        var moved = MessageActivity.Matching(context, session, MessageEventType.MovedToErrorQueue, _predicate);
        var subject = MessageActivity.Subject(typeof(TMessage), _predicate is not null);

        if (!_expectDeadLetter)
        {
            if (moved.Count > 0)
            {
                throw Failure.Create(
                    context.CurrentStepLabel,
                    $"{context.ActionLabel} dead-lettered {subject}.{Environment.NewLine}Handler activity:{Environment.NewLine}{MessageActivity.Format(context, session)}");
            }

            return;
        }

        var match = moved.FirstOrDefault(r => AnyException || (r.Exception is not null && ExceptionClassifier.FindMatch<TException>(r.Exception) is not null));
        if (match is null)
        {
            var cause = AnyException ? string.Empty : $" because of {Failure.TypeName(typeof(TException))}";
            throw Failure.Create(
                context.CurrentStepLabel,
                $"{context.ActionLabel} did not dead-letter {subject}{cause}.{Environment.NewLine}Handler activity:{Environment.NewLine}{MessageActivity.Format(context, session)}");
        }

        var storage = context.Host.Services.GetRequiredService<IWolverineRuntime>().Storage;
        if (storage is NullMessageStore)
        {
            return;
        }

        var stored = await storage.DeadLetters.DeadLetterEnvelopeByIdAsync(match.Envelope!.Id).ConfigureAwait(false);
        if (stored is null)
        {
            throw Failure.Create(
                context.CurrentStepLabel,
                $"{context.ActionLabel} moved {subject} to the error queue, but Wolverine's dead-letter storage has no envelope {match.Envelope.Id}");
        }
    }
}
