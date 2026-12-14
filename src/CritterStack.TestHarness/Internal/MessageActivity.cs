// -----------------------------------------------------------------------
// <copyright file="MessageActivity.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text;
using CritterStack.TestHarness.Internal.Steps;
using Wolverine.Tracking;

namespace CritterStack.TestHarness.Internal;

/// <summary>
/// Reads the most recent action's tracked session for the message assertions, and formats what it recorded.
/// </summary>
internal static class MessageActivity
{
    /// <summary>
    /// Gets the most recent action's tracked session, failing when there is none.
    /// </summary>
    /// <param name="context">The scenario context.</param>
    /// <returns>The tracked session.</returns>
    internal static ITrackedSession Require(ScenarioContext context) =>
        context.TrackedSession
            ?? throw Failure.Create(
                context.CurrentStepLabel,
                $"{context.ActionLabel} threw, so there is no tracked session to check",
                context.ActionException);

    /// <summary>
    /// Gets the records of one event type whose message is a <typeparamref name="TMessage"/> matching the predicate.
    /// </summary>
    /// <typeparam name="TMessage">The message type.</typeparam>
    /// <param name="context">The scenario context, for predicate failures.</param>
    /// <param name="session">The tracked session.</param>
    /// <param name="eventType">The event type.</param>
    /// <param name="predicate">Optional filter.</param>
    /// <returns>The matching records, in order.</returns>
    internal static IReadOnlyList<EnvelopeRecord> Matching<TMessage>(
        ScenarioContext context,
        ITrackedSession session,
        MessageEventType eventType,
        Func<TMessage, bool>? predicate) =>
        [.. session.AllRecordsInOrder(eventType).Where(r => Matches(context, r, predicate))];

    /// <summary>
    /// Tells whether a record's message is a <typeparamref name="TMessage"/> matching the predicate.
    /// </summary>
    /// <typeparam name="TMessage">The message type.</typeparam>
    /// <param name="context">The scenario context, for predicate failures.</param>
    /// <param name="record">The record.</param>
    /// <param name="predicate">Optional filter.</param>
    /// <returns>True on a match.</returns>
    internal static bool Matches<TMessage>(ScenarioContext context, EnvelopeRecord record, Func<TMessage, bool>? predicate) =>
        record.Message is TMessage message && (predicate is null || Predicates.Evaluate(context, () => predicate(message)));

    /// <summary>
    /// Describes what is being looked for, for example <c>ChargeCard matching the predicate</c>.
    /// </summary>
    /// <param name="messageType">The message type.</param>
    /// <param name="hasPredicate">Whether a predicate was given.</param>
    /// <returns>The description.</returns>
    internal static string Subject(Type messageType, bool hasPredicate) =>
        Failure.TypeName(messageType) + (hasPredicate ? " matching the predicate" : string.Empty);

    /// <summary>
    /// Lists the handler activity of the session for failure messages: every attempt, retry, dead letter and schedule,
    /// with the message as JSON.
    /// </summary>
    /// <param name="context">The scenario context, for the serializer.</param>
    /// <param name="session">The tracked session.</param>
    /// <returns>One line per record, or <c>(no handler activity)</c>.</returns>
    internal static string Format(ScenarioContext context, ITrackedSession session)
    {
        var builder = new StringBuilder();
        foreach (var record in session.AllRecordsInOrder())
        {
            var what = record.MessageEventType switch
            {
                MessageEventType.ExecutionStarted => $"attempt {record.AttemptNumber + 1}",
                MessageEventType.MovedToErrorQueue => $"dead-lettered after {Failure.TypeName(record.Exception?.GetType() ?? typeof(Exception))}",
                MessageEventType.Requeued => record.Envelope?.ScheduledTime is { } at ? $"retry scheduled for {at:O}" : "requeued",
                MessageEventType.Discarded => "discarded",
                MessageEventType.MessageFailed => $"failed with {Failure.TypeName(record.Exception?.GetType() ?? typeof(Exception))}",
                MessageEventType.Sent when record.WasScheduled => $"scheduled for {record.Envelope?.ScheduledTime:O}",
                MessageEventType.Sent => "sent",
                MessageEventType.ExecutionFinished or MessageEventType.Received or MessageEventType.MessageSucceeded => null,
                MessageEventType.NoRoutes when record.Message is ActivityCondition.SettleMarker => null,
                _ => record.MessageEventType.ToString(),
            };

            if (what is not null && record.Message is { } message)
            {
                builder.Append("  ").Append(what).Append(": ").Append(Failure.TypeName(message.GetType())).Append(' ')
                    .AppendLine(PayloadFormatter.Json(context, message));
            }
        }

        return builder.Length == 0 ? "  (no handler activity)" : builder.ToString().TrimEnd();
    }
}
