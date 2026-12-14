// -----------------------------------------------------------------------
// <copyright file="ScheduledRecords.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Wolverine;
using Wolverine.Tracking;

namespace CritterStack.TestHarness.Internal;

/// <summary>
/// Finds the messages a tracked session scheduled for later: scheduled sends (including saga timeouts) and envelopes
/// an error policy rescheduled (<c>ScheduleRetry</c>), one record per envelope.
/// </summary>
internal static class ScheduledRecords
{
    /// <summary>How far a scheduled delay may be from the expected one and still match.</summary>
    internal static readonly TimeSpan DelayTolerance = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Gets one record per envelope scheduled for later during the session.
    /// </summary>
    /// <param name="session">The tracked session.</param>
    /// <returns>The records, in the order they happened.</returns>
    internal static IReadOnlyList<EnvelopeRecord> Of(ITrackedSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return [.. session.AllRecordsInOrder()
            .Where(r => r.Envelope is not null && r.Message is not null && IsScheduled(r))
            .GroupBy(r => r.Envelope!.Id)
            .Select(g => g.First())];
    }

    /// <summary>
    /// Gets how far ahead an envelope was scheduled: the delay it was sent with; for a rescheduled retry, the time
    /// from the failure that rescheduled it to its scheduled time; otherwise the time from sending.
    /// </summary>
    /// <param name="envelope">The envelope.</param>
    /// <param name="requeuedAt">When each requeued envelope was requeued, from the action.</param>
    /// <returns>The delay, or null when it has no scheduled time.</returns>
    internal static TimeSpan? DelayOf(Envelope envelope, IReadOnlyDictionary<Guid, DateTimeOffset> requeuedAt)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(requeuedAt);
        if (envelope.ScheduleDelay is { } delay)
        {
            return delay;
        }

        var from = requeuedAt.TryGetValue(envelope.Id, out var at) ? at : envelope.SentAt;
        return envelope.ScheduledTime - from;
    }

    /// <summary>
    /// Describes a delay to the second, for failure messages.
    /// </summary>
    /// <param name="delay">The delay.</param>
    /// <returns>For example <c>01:00:00</c>, or <c>(no scheduled time)</c>.</returns>
    internal static string Describe(TimeSpan? delay) =>
        delay is { } d ? TimeSpan.FromSeconds(Math.Round(d.TotalSeconds)).ToString() : "(no scheduled time)";

    private static bool IsScheduled(EnvelopeRecord record) =>
        IsScheduledSend(record) || IsRescheduledRetry(record);

    private static bool IsScheduledSend(EnvelopeRecord record) =>
        record.MessageEventType == MessageEventType.Scheduled || record.WasScheduled || record.Envelope!.Status == EnvelopeStatus.Scheduled;

    private static bool IsRescheduledRetry(EnvelopeRecord record) =>
        record.MessageEventType == MessageEventType.Requeued && record.Envelope!.ScheduledTime > record.Envelope.SentAt;
}
