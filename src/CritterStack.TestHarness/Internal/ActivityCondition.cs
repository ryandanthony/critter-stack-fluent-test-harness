// -----------------------------------------------------------------------
// <copyright file="ActivityCondition.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using Wolverine.Tracking;

namespace CritterStack.TestHarness.Internal;

/// <summary>
/// Decides when a tracked action's activity is over (ADR-0022). A Wolverine condition replaces the tracked session's
/// own "every envelope is complete" rule, so this one repeats that rule from the records it sees, then adds two cases
/// the default gets wrong for error policies:
/// <list type="bullet">
/// <item>An envelope whose last record is <c>Requeued</c> and that is now scheduled for later (a <c>ScheduleRetry</c>)
/// is settled. By default it keeps the session open until the timeout.</item>
/// <item>When a failure record (dead letter, discard, requeue, failure) was seen and a message type that a later
/// <c>ThenPublished</c> expects hasn't been sent yet, the session waits for it, up to a short grace period. An error
/// policy's <c>And(...)</c> action runs after the terminal <c>MovedToErrorQueue</c> record, so the message it publishes
/// would otherwise arrive after the session ended.</item>
/// </list>
/// Wolverine only re-checks a condition when a record arrives, so <see cref="TrackedActivity"/> nudges the session when
/// <see cref="NeedsNudge"/> says a re-check would now pass.
/// </summary>
internal sealed class ActivityCondition : ITrackedCondition
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, List<EnvelopeRecord>> _envelopes = [];
    private readonly HashSet<Type> _sentTypes = [];
    private readonly Dictionary<Guid, DateTimeOffset> _requeuedAt = [];
    private readonly IReadOnlySet<Type> _expected;
    private readonly TimeSpan _grace;
    private DateTimeOffset? _settledSince;
    private bool _failureSeen;
    private bool _gaveUp;
    private bool _lastCheckPassed = true;

    /// <summary>
    /// Initializes a new instance of the <see cref="ActivityCondition"/> class.
    /// </summary>
    /// <param name="expected">Message types later <c>ThenPublished</c> steps expect.</param>
    /// <param name="grace">How long to wait for an expected message after the activity settled with a failure.</param>
    internal ActivityCondition(IReadOnlySet<Type> expected, TimeSpan grace)
    {
        _expected = expected;
        _grace = grace;
    }

    /// <summary>Gets the message type the harness records to make Wolverine re-check the condition.</summary>
    /// <value>The marker type.</value>
    internal static Type MarkerType => typeof(SettleMarker);

    /// <inheritdoc/>
    [SuppressMessage("Major Code Smell", "S3872:Parameter names should not duplicate the names of their methods", Justification = "The name comes from Wolverine's ITrackedCondition.Record(EnvelopeRecord record).")]
    public void Record(EnvelopeRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (record.Envelope is null || record.Message is SettleMarker)
        {
            return;
        }

        lock (_lock)
        {
            if (!_envelopes.TryGetValue(record.Envelope.Id, out var records))
            {
                records = [];
                _envelopes[record.Envelope.Id] = records;
            }

            records.Add(record);
            if (record.MessageEventType == MessageEventType.Sent && record.Message is not null)
            {
                _sentTypes.Add(record.Message.GetType());
            }

            if (record.MessageEventType == MessageEventType.Requeued)
            {
                _requeuedAt[record.Envelope.Id] = TimeProvider.System.GetUtcNow();
            }

            if (record.MessageEventType is MessageEventType.MovedToErrorQueue or MessageEventType.Discarded
                or MessageEventType.MessageFailed or MessageEventType.Requeued)
            {
                _failureSeen = true;
            }

            _settledSince = null;
        }
    }

    /// <inheritdoc/>
    public bool IsCompleted()
    {
        lock (_lock)
        {
            _lastCheckPassed = IsSettledLocked() && (_gaveUp || !WaitingForExpectedLocked());
            return _lastCheckPassed;
        }
    }

    /// <summary>
    /// Gets when each requeued envelope was last requeued, so a rescheduled retry's delay can be measured from the
    /// failure that scheduled it rather than from when the message was first sent.
    /// </summary>
    /// <returns>Envelope id to the time its last <c>Requeued</c> record arrived.</returns>
    internal IReadOnlyDictionary<Guid, DateTimeOffset> RequeuedAt()
    {
        lock (_lock)
        {
            return new Dictionary<Guid, DateTimeOffset>(_requeuedAt);
        }
    }

    /// <summary>
    /// Gets a value indicating whether every envelope is complete or rescheduled for later, whatever is still expected.
    /// A timed-out session that is settled timed out only waiting for an expected message, which isn't a failure.
    /// </summary>
    /// <value>True when nothing is still in flight.</value>
    internal bool IsSettled
    {
        get
        {
            lock (_lock)
            {
                return IsSettledLocked();
            }
        }
    }

    /// <summary>
    /// Tells whether a re-check would now complete the session though Wolverine's last check failed and no record has
    /// arrived since to trigger another: an envelope was rescheduled after its last record, or the grace period for an
    /// expected message has run out.
    /// </summary>
    /// <param name="now">The current time.</param>
    /// <returns>True when the session should be nudged.</returns>
    internal bool NeedsNudge(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_lastCheckPassed || !IsSettledLocked())
            {
                return false;
            }

            if (!WaitingForExpectedLocked() || _gaveUp)
            {
                return true;
            }

            _settledSince ??= now;
            if (now - _settledSince.Value >= _grace)
            {
                _gaveUp = true;
                return true;
            }

            return false;
        }
    }

    private bool WaitingForExpectedLocked() => _failureSeen && _expected.Any(t => !_sentTypes.Any(t.IsAssignableFrom));

    private bool IsSettledLocked()
    {
        var now = TimeProvider.System.GetUtcNow();
        foreach (var records in _envelopes.Values)
        {
            if (records.TrueForAll(r => r.IsComplete))
            {
                continue;
            }

            var last = records[^1];
            if (last.MessageEventType == MessageEventType.Requeued && last.Envelope?.ScheduledTime > now)
            {
                continue;
            }

            return false;
        }

        return true;
    }

    /// <summary>The message of the record the harness adds to make Wolverine re-check the condition.</summary>
    /// <param name="Id">A fresh id, so every marker is its own message.</param>
    internal sealed record SettleMarker(Guid Id);
}
