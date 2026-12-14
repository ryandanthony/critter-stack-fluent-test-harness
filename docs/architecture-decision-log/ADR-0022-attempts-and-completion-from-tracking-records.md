# ADR-0022: Attempts and completion are read from tracking records

- **Status:** accepted
- **Date:** 2026-12-14
- **Deciders:** Ryan
- **Source:** the same probe and Wolverine source as [ADR-0021](./ADR-0021-send-under-tracking-records-failures.md), 2026-12-14

## Context

[PDR-0015](../product-decision-log/PDR-0015-error-policies-scheduled-messages-and-sagas.md) needs attempt counts, retries, dead letters and schedules from one action, and needs the action to end at the right time. Verified on the floor and on 6.64.2:

| Case | What happens |
|---|---|
| Each attempt of a queued handler | one `ExecutionStarted` record; its `AttemptNumber` (the envelope's `Attempts`) is 0 for the first run, 1 for the second, and so on. `RetryWithCooldown` adds no other record |
| A session's completion | re-checked only when a record arrives: every envelope's records must be complete. With a `WaitForCondition`, the conditions replace that rule entirely |
| `MovedToErrorQueue` | terminal: it completes the envelope, and the session completes on that record |
| A policy `…MoveToErrorQueue().And(publish FailedTo…)` | the `And` action runs after `MovedToErrorQueue` is recorded, so the session has already completed. The published message's `Sent` lands after the session or, worse, in the next scenario's session |
| `ScheduleRetry(1h)` on a durable local queue | records `Requeued`, then sets `ScheduledTime` and writes the envelope back. `Requeued` isn't terminal and nothing else follows, so the session runs into its timeout |
| A saga's `TimeoutMessage` | a `Sent` record with `WasScheduled`, `Status` `Scheduled` and `ScheduleDelay` set, complete at once |
| `PlayScheduledMessagesAsync` | replays envelopes whose record is `Scheduled`, `WasScheduled` or whose envelope `Status` is `Scheduled`, invoking local ones inline with the original tenant |

## Decision

- **Counting.** `ThenAttempts<T>` counts `ExecutionStarted` records whose message is a matching `T`. `ThenRetried<T>` groups those by envelope id and sums each count minus one. The predicate filters by message, so tests on a shared host can count only their own id.
- **Dead letters** are `MovedToErrorQueue` records (the exception is on the record), checked against storage as ADR-0021 says.
- **Scheduled messages** (`ThenScheduled`, and the pre-check of `WhenScheduledMessagesPlayed`) are, one per envelope, the records Wolverine's own replay uses (`Scheduled`, `WasScheduled`, `Status` `Scheduled`) plus a `Requeued` record whose envelope's `ScheduledTime` is after its `SentAt` (a rescheduled retry). The delay is `ScheduleDelay` when set. For a rescheduled retry it is `ScheduledTime` minus the moment the condition saw the `Requeued` record, because `SentAt` is when the message was first sent and the failed attempt before it can take a second on a cold host. Otherwise it is `ScheduledTime - SentAt`. It matches the expected delay to within one second.
- **Completion: `ActivityCondition`.** Every tracked action registers one `ITrackedCondition`. It keeps the records it sees per envelope and is complete when:
  1. every envelope's records are all complete (Wolverine's own rule, repeated because a condition replaces it), **or** its last record is `Requeued` and its `ScheduledTime` is in the future (rescheduled for later); **and**
  2. if a failure record was seen (`MovedToErrorQueue`, `Discarded`, `MessageFailed`, `Requeued`), every message type a following `ThenPublished` expects has been sent, or a one-second grace period since the activity settled has passed.

  The runner gives each tracked action the `ThenPublished` types that follow it, the same way it plans stream snapshots ([ADR-0006](./ADR-0006-appended-events-by-version-snapshot.md)). The wait only happens after a failure, so passing scenarios and failures in ordinary code don't slow down.
- **Nudging.** Wolverine only re-checks conditions when a record arrives, and in both new cases none will: the rescheduled envelope sets its `ScheduledTime` after its last record, and a grace period ends without one. `TrackedActivity` polls the condition every 20 ms while the action runs. When Wolverine's last check failed and a re-check would now pass, it records `NoRoutes` for a harness-only `SettleMarker` message through `IWolverineRuntime.MessageTracking`, which makes the session re-check. The marker is terminal, has no effect on the service, and the condition and every assertion ignore it.
- **Timeouts.** The session runs with `DoNotAssertOnTimeout()`. A timed-out session is a tracking timeout failure ([ADR-0008](./ADR-0008-exception-classification-by-origin.md)) only when the condition says work was still in flight. A session that timed out only waiting for an expected message ends normally, and the `ThenPublished` that expected it fails with the usual message.

## Consequences

- `ScheduleRetry` scenarios end as soon as the retry is scheduled, and a policy's after-dead-letter failure event is seen by `ThenPublished`, under every tracked action.
- The completion rule now lives in the harness, not in Wolverine. If Wolverine changes when it marks records complete, the condition follows automatically, because it reads the same `IsComplete` flags. If Wolverine changes which records it emits, the probe's cases are covered by tests that run on the floor and the latest releases ([ADR-0018](./ADR-0018-critter-stack-floor-and-latest.md)).
- A scenario that expects a message a failed action never sends waits one extra second before failing.
- The marker shows up in Wolverine's own activity dumps as a `NoRoutes` record, and as a `NoRoutes` log line.
