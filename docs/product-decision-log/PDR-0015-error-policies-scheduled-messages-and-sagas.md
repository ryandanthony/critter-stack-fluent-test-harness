# PDR-0015: Scenarios can test error policies, scheduled messages and sagas

- **Status:** accepted
- **Date:** 2026-12-14
- **Deciders:** Ryan
- **Source:** [mise ADR-0025](https://github.com/ryandanthony/mise/blob/main/docs/architecture-decision-log/ADR-0025-critter-stack-test-harness.md) (Harness additions), [mise G06](https://github.com/ryandanthony/mise/blob/main/docs/implementation-plan/G06-test-harness-sagas-and-retries.md); runtime probe on Marten 9.44.0 / WolverineFx 6.44.0 and Marten 9.62.0 / WolverineFx 6.64.2, 2026-12-14
- **Supersedes:** nothing. No record ruled these out; v1 ([PDR-0001](./PDR-0001-fluent-scenarios-on-the-services-own-host.md)) only had no steps for them.

## Context

Most of a Marten and Wolverine service's risk sits outside the happy path: what an error policy does (retry with a cooldown, schedule a retry, dead-letter, publish a `FailedTo…` event), what a saga does with every step event, an out-of-order or late one, and its timeout. Wolverine's tracked session records all of it (`MessageFailed`, `MovedToErrorQueue`, `Requeued`, `Scheduled`, `PlayScheduledMessagesAsync`), but the harness had no step to assert on it. A test author had to leave the scenario for Alba and Wolverine tracking, query the dead-letter table and load saga documents by hand.

Two things got in the way even inside a scenario:

- `When` invokes inline, where Wolverine applies only `Retry` and `RetryWithCooldown`. A queued handler's full policy (dead letter, scheduled retry, custom actions) only runs when the message goes through its queue.
- A failure the policy handled on purpose still failed the scenario: a cascaded failure surfaces as an `AggregateException` that has to be claimed with `ThenThrows`, and then no message assertion could run, because the action "threw".

## Decision

Scenarios can drive a message through its queue and assert on what its error policy, the scheduler and a saga did.

**Send through the queue.**

- `WhenSent(() => message)` sends a message to the endpoint Wolverine routes it to (`SendAsync`); `WhenPublished(() => message)` publishes it (`PublishAsync`). Both run under tracking, after projection sync, for the scenario's tenant, like `When`. The handler runs from its queue, so its full error policy applies.
- Handler failures under `WhenSent` and `WhenPublished` are recorded for the assertions below, not thrown, so a provoked failure doesn't fail the scenario and there is nothing for `ThenThrows` to claim. A message with no route fails at once: that is a setup bug ([PDR-0004](./PDR-0004-handler-exceptions-are-assertable.md)).
- The message the action sends itself doesn't count as published by it.

**Retries and dead letters**, after any tracked action (`When`, `WhenHttp`, `WhenSent`, `WhenPublished`, `WhenScheduledMessagesPlayed`):

- `ThenAttempts<T>(n, predicate?)`: handlers ran for matching `T` messages `n` times in all, first runs and retries.
- `ThenRetried<T>(n, predicate?)`: `n` of those runs were retries.
- `ThenDeadLettered<T>(predicate?)` and `ThenDeadLettered<T, TException>(predicate?)`: a matching `T` was moved to the error queue (because of a `TException`), and it is in Wolverine's dead-letter storage when the host has durable storage.
- `ThenNotDeadLettered<T>(predicate?)`.

**Scheduled messages.**

- `ThenScheduled<T>(predicate?, delay?)`: a matching `T` was scheduled for later: a delayed send, a saga timeout or a retry the policy scheduled. The delay matches to within a second.
- Scheduled messages never run on their own during a scenario. `WhenScheduledMessagesPlayed()` plays what the previous action scheduled, now, with Wolverine's `PlayScheduledMessagesAsync`, and is the action for the Thens after it.
- An action whose policy scheduled a retry ends when nothing else is in flight. It doesn't wait for the retry or for the tracking timeout.

**Documents and sagas.**

- `GivenDocument<T>(document)` stores a document for the scenario's tenant in the current store: reference data, or a saga at a given step.
- `ThenDocument<T>(id, predicate?)` and `ThenNoDocument<T>(id)` load a document by id for the scenario's tenant, after projection sync, and assert it exists and matches, or doesn't exist (a completed saga). They work after any action, including `WhenQuery`.

**Negative cascade.** `ThenNotPublished<T>(predicate?)`: the action sent no matching `T`.

**Failures stay visible under `When`.** A cascaded failure under `When` and `WhenHttp` is still captured for `ThenThrows` as an `AggregateException`, as before. Once it is claimed, the message assertions above read the action's tracked session, so a test can claim the failure and then check the retries, the dead letter and the failure event.

**A failure event published after the dead letter is seen.** When a policy moves a message to the error queue and then publishes a `FailedTo…` event (`…MoveToErrorQueue().And(...)`), a `ThenPublished` for that event passes. The action waits up to a second for a message a `ThenPublished` expects, but only after a failure was recorded.

Failure messages name the step and show the handler activity of the action: each attempt, retry, schedule and dead letter, with the message as JSON ([PDR-0005](./PDR-0005-failures-show-the-actual-data.md)).

All of this is new API, so it is a minor release.

## Alternatives considered

- **Service-local helpers in each consumer** (query `wolverine_dead_letters`, load saga documents by hand). Rejected: each service, and each swarm worker writing a slice, would invent its own, which is what the harness exists to stop.
- **Make `When` stop throwing for handled failures.** Rejected: it changes the meaning of every existing `When` scenario that claims a cascaded failure with `ThenThrows`. `WhenSent` is the explicit way to say "this failure is the behaviour under test".
- **Wait for the scheduled retry in real time.** Rejected: scenarios would take as long as the delay, and test hosts would need production-shaped delays shortened everywhere. Playing is instant.
- **Assert dead letters only from Postgres.** Rejected as the only source: the tracked record carries the exception and the attempt, and works without durable storage. Postgres is checked as well when the host has it.

## Consequences

- Design in [ADR-0021](../architecture-decision-log/ADR-0021-send-under-tracking-records-failures.md) and [ADR-0022](../architecture-decision-log/ADR-0022-attempts-and-completion-from-tracking-records.md).
- The test service gains durable local queues, three step handlers with their own policies (retry with cooldown then dead letter plus a published failure event, scheduled retry, none) and a Marten-persisted saga with a scheduled timeout and `NotFound` handlers, on its own host.
- Every tracked action now uses the harness's own completion rule (ADR-0022), which is the one place this release changes behaviour that existing scenarios could see: a cascaded `ScheduleRetry` no longer runs into the tracking timeout.

## Non-goals

- Retrying a played message on its queue. `PlayScheduledMessagesAsync` invokes a local message inline, where only `Retry` and `RetryWithCooldown` apply, so a played retry that fails again surfaces for `ThenThrows`, not as another scheduled retry or a dead letter.
- Replaying or discarding dead letters.
- Asserting on a saga's history across runs. A saga is a document; its past is the events and messages the scenario saw.
- Several tenants in one scenario ([PDR-0007](./PDR-0007-one-tenant-per-scenario.md)).
