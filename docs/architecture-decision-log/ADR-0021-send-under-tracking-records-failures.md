# ADR-0021: Sending under tracking records failures instead of throwing

- **Status:** accepted
- **Date:** 2026-12-14
- **Deciders:** Ryan
- **Source:** runtime probe on a host with durable local queues and per-handler policies, Marten 9.44.0 / WolverineFx 6.44.0 and Marten 9.62.0 / WolverineFx 6.64.2, 2026-12-14; Wolverine source at `V6.44.0` (`TrackedSession`, `EnvelopeHistory`, `MoveToErrorQueue`, `ScheduledRetryContinuation`)

## Context

[PDR-0015](../product-decision-log/PDR-0015-error-policies-scheduled-messages-and-sagas.md) adds `WhenSent` and `WhenPublished`, which put a message on its queue so its full error policy runs, and expects a provoked failure not to fail the scenario. Verified on the floor and on 6.64.2, with identical results:

| Case | What the tracked session records |
|---|---|
| `SendAsync` to a durable local queue, policy `RetryWithCooldown(10ms, 10ms).Then.MoveToErrorQueue()`, handler always throws | `Sent`, `Received`, then `ExecutionStarted`/`ExecutionFinished` per attempt (3), then `MovedToErrorQueue` carrying the exception. No `MessageFailed`. `AllExceptions()` holds the exception, and by default the session throws `AggregateException` after it completes |
| the same, handler throws once then succeeds | 2 attempts, `MessageSucceeded`, the cascade; `AllExceptions()` is empty |
| a handler with no policy | 1 attempt, then `MovedToErrorQueue` |
| `InvokeAsync` of a command that cascades the failing step | the same step records under the same session, and the session throws `AggregateException` |
| `InvokeAsync` of the failing step itself | the inline handler's exception is thrown from the execution, before any completion check |
| `DeadLetterEnvelopeByIdAsync(envelopeId)` after `MovedToErrorQueue` on the durable host | the stored dead letter, with the exception type and message type |
| `DoNotAssertOnExceptionsDetected()` | the session returns normally with the same records |

## Decision

- **`WhenMessageStep`** implements `WhenSent` (`IMessageContext.SendAsync`) and `WhenPublished` (`PublishAsync`), with `DeliveryOptions { TenantId }` under `ForTenant`. Like `When`, it builds the message when the step runs, syncs projections if dirty, snapshots the streams its appended-event assertions read, and runs under tracking with the scenario's `TrackingTimeout` and `IncludeExternalMessages`.
- **Every tracked action runs with `DoNotAssertOnExceptionsDetected()` and `DoNotAssertOnTimeout()`** (through `TrackedActivity`, see [ADR-0022](./ADR-0022-attempts-and-completion-from-tracking-records.md)), so the harness always gets the session back. What happens next depends on the action:
  - `WhenSent` and `WhenPublished` keep the session and capture nothing. A recorded failure is data for the Thens, and `ThenThrows` finds nothing to claim.
  - `When`, `WhenHttp` and `WhenScheduledMessagesPlayed` turn the session's `AllExceptions()` into the same `AggregateException` Wolverine would have thrown and capture it for `ThenThrows`, as before ([ADR-0008](./ADR-0008-exception-classification-by-origin.md)). They now also keep the session, so after the claim the message assertions can read it. An exception thrown by an inline handler still comes out of the execution and is captured as itself, with no session, as before.
- **A message with no route fails at once.** `SendAsync` throws `IndeterminateRoutesException`, which the classifier already treats as infrastructure. A `PublishAsync` that Wolverine records as `NoRoutes` for the sent message fails the step the same way.
- **The action's own message isn't "published by it".** The step remembers the message instance it sent; `ThenPublished` and `ThenNotPublished` leave that instance out of the `Sent` records.
- **Dead letters are checked in two places.** `ThenDeadLettered` needs a `MovedToErrorQueue` record whose message matches (and whose exception matches `TException` by `ExceptionClassifier.FindMatch`, so an `AggregateException` wrapper still matches). Then, unless the runtime's `Storage` is Wolverine's `NullMessageStore`, `Storage.DeadLetters.DeadLetterEnvelopeByIdAsync(envelopeId)` must return the stored envelope.
- **`WhenScheduledMessagesPlayed`** calls the previous action's `ITrackedSession.PlayScheduledMessagesAsync(TrackingTimeout)`. Wolverine copies the parent session's settings to the replay, so it doesn't throw on recorded exceptions or on its timeout either; the step checks both itself. Before playing, the step fails if the previous action has no session (it threw, or was a `WhenQuery`) or scheduled nothing, rather than letting Wolverine throw its "No scheduled messages recorded" exception, which would look like a handler exception.

## Consequences

- One code path for tracking across `When`, `WhenHttp`, `WhenSent` and `WhenPublished`, so the timeout and failure rules can't drift apart.
- Existing scenarios see the same `ThenThrows` behaviour. The difference is that a Then after a claimed cascaded failure can now read the session, where it used to fail with "threw, so there is no tracked session".
- The harness depends on `DoNotAssertOnExceptionsDetected`, `DoNotAssertOnTimeout`, `PlayScheduledMessagesAsync`, `IWolverineRuntime.Storage.DeadLetters` and `NullMessageStore`, all public at the floor ([ADR-0018](./ADR-0018-critter-stack-floor-and-latest.md)).
- A played local message runs inline, so a played retry that fails again surfaces for `ThenThrows` rather than running the queue's policy (PDR-0015 non-goal).
