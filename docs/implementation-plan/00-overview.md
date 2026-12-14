# Implementation plan: CritterStack.TestHarness

v1 is built: every todo in the original plan is done and CI is green. This plan records what v1 delivered and lists the candidate packets for what comes next. A packet that needs a decision not on record stops and gets a PDR or ADR written first ([ADR-0001](../architecture-decision-log/ADR-0001-decision-logs-design-and-plan.md)).

## Starting point (2026-11-17)

- Harness library: about 3,400 lines in `src/CritterStack.TestHarness/`, public API as in [design/01-harness-design.md](../design/01-harness-design.md#fluent-stage-interfaces).
- Test suite: 204 tests, real Postgres via Testcontainers, four hosts (no daemon, daemon, poison daemon, string stream ids), three of which also register ancillary stores ([ADR-0003](../architecture-decision-log/ADR-0003-real-postgres-test-hosts.md), [ADR-0019](../architecture-decision-log/ADR-0019-one-stream-key-for-guid-string-and-typed-ids.md), [ADR-0020](../architecture-decision-log/ADR-0020-ancillary-stores-per-step-and-synced-together.md)). Doc samples and API coverage enforced ([ADR-0012](../architecture-decision-log/ADR-0012-docs-and-portability-enforced-by-tests.md)).
- CI (`build.yml`) green on GitHub for everything pushed. Packs `CritterStack.TestHarness` on every run and proves it installs into a consumer ([ADR-0013](../architecture-decision-log/ADR-0013-ship-the-harness-as-a-nuget-package.md)).
- Published on nuget.org: **1.3.3** (2026-11-17, first publish, manual), **1.3.4** (2026-11-17, first automatic release, [ADR-0017](../architecture-decision-log/ADR-0017-release-automatically-on-push-to-main.md)), **1.4.0** (2026-11-17, string and strongly typed stream ids, P06), and **1.5.0** (2026-11-17, ancillary stores, P07). Each version has a matching `v*` tag and GitHub release.
- Marten, WolverineFx and Alba are a floor (9.44.0, 6.44.0, 8.5.3), the package's open-ended minimum, tested on the floor and on the latest releases (Marten 9.62.0, WolverineFx 6.64.2, Alba 9.0.0 on 2026-11-17) ([ADR-0018](../architecture-decision-log/ADR-0018-critter-stack-floor-and-latest.md), P04).
- No service uses the harness yet. P01 (first consumer) was skipped on 2026-11-17 and won't be picked up again.

## Packets

Status: **ready** (fully specified), **outline** (written in full when it is next in line), **needs decision** (a record must be written first), **skipped** (decided against; don't pick it up again). **Shipped in** is the first nuget.org version that contains the packet; a dash means it isn't done or doesn't change the package.

| Packet | Outcome | Implements | Depends on | Status | Shipped in |
|---|---|---|---|---|---|
| P01 First consumer | One real service (Mise, which runs Marten + Wolverine, [mise ADR-0012](https://github.com/ryandanthony/mise/blob/main/docs/architecture-decision-log/ADR-0012-marten-and-wolverine.md)) adds the package and has at least one scenario per handler type green in its CI | PDR-0010 | P03 (done) | skipped 2026-11-17, don't pick up again | - |
| P02 Tutorial walk-through | Someone new follows `tutorials/first-scenario.md` by hand from a clean clone; every gap found is fixed in the page and its `DocSamples/` test | PDR-0009 | none | outline, not started | - |
| P03 First publish | Resolve ADR-0013's **Open** item (repo visibility vs feed), add the nuget.org trusted-publishing policy, run the release workflow; `CritterStack.TestHarness` is installable | ADR-0013 | none | done 2026-11-17 | 1.3.3 |
| P04 Critter Stack upgrade | New Marten, Wolverine and Alba releases need no harness upgrade: the floor stays the package minimum, and every push to `main` plus a weekly run test the floor-built harness on the latest releases, opening a `compatibility` issue when one breaks | ADR-0018 (supersedes ADR-0002's pins), ADR-0007, 0008 | none | done 2026-11-17 | - (CI and test infrastructure only; the package's dependencies are unchanged) |
| P05 NuGet package | Packable project, `just pack`, `just package-check`, CI artifact and manual release job | PDR-0010, ADR-0013 | none | done | 1.3.3 |
| P06 String stream ids | `string` and strongly typed id overloads of every stream method; an id of the wrong kind for the store fails before any step; a fourth test host with string ids | PDR-0013 (supersedes PDR-0008's string-id bullet), ADR-0019 | none | done 2026-11-17 | 1.4.0 |
| P07 Ancillary stores | `InStore<TStore>()` on Given and Then stages, `HarnessOptions.UseStore<TStore>()`, several stores per scenario, projection sync and shard-failure watching per store | PDR-0014 (supersedes PDR-0008's ancillary-store bullet), ADR-0020 | none | done 2026-11-17 | 1.5.0 |
| P08 HTTP endpoints | `WhenHttp`, `IHttpStage`, `HttpTenant`, tests and how-to | PDR-0011, ADR-0014 | none | done | 1.3.3 |
| P09 Docs site | Docusaurus site over `docs/` (`website/`, `just docs-site`), built on every docs change, deployed to Pages | PDR-0012, ADR-0015 | none | done, live at https://ryandanthony.github.io/critter-stack-fluent-test-harness/ | - (not in the package) |
| P10 Projection-error flake | Apply errors the daemon hits outside the forced catch-up fail the next action, so `ProjectionErrorTests` is stable on 1-CPU runners (CI was red on `main`) | ADR-0016 | none | done | 1.3.3 |
| P12 Error policies, schedules and sagas | `WhenSent`/`WhenPublished` through the queue, `ThenAttempts`, `ThenRetried`, `ThenDeadLettered`, `ThenNotDeadLettered`, `ThenScheduled`, `WhenScheduledMessagesPlayed`, `ThenNotPublished`, `GivenDocument`, `ThenDocument`, `ThenNoDocument`; a fifth test host with durable local queues and per-handler policies; Mise pins the release and has a failing-message scenario (mise issue #65) | PDR-0015, ADR-0021, ADR-0022 | none | done 2026-12-14 | 1.6.0 |
| P11 Automatic releases | Every push to `main` with a `feat`/`fix`/`perf`/breaking commit since the last tag publishes to nuget.org, tags and creates a GitHub release. GitVersion no longer burns numbers on docs commits. `main` protected | ADR-0017 | P03 | done | - (CI only; first automatic release was 1.3.4) |

1.3.4 adds one package change over 1.3.3: the nuget.org project URL points at the docs site (`c5808f9`).

### Outlines

- **P01 First consumer.** Skipped on 2026-11-17 by the owner's decision, and not to be picked up again. The packaged-consumer check (`just package-check`) and the acceptance check against nuget.org after each release stand in for a real consumer. The original outline: follow `how-to/add-to-a-service.md` literally in the consuming repo. Anything the guide misses is a doc fix here. Anything the harness can't express is either a `HarnessOptions` field (ADR-0013) or a new record. Done when the consumer's CI runs the scenarios.
- **P02 Tutorial walk-through.** Today the tutorial is only proven by `FirstScenarioSamples`; nobody has read it as a newcomer.
- **P03 First publish.** Done: repo made public and renamed `critter-stack-fluent-test-harness`, trusted-publishing policy added, 1.3.3 published by a manual run on 2026-11-17.
- **P04 Upgrade.** Done differently from the outline. Bumping the pins would have raised every consumer's minimum to Alba 9 and Marten 9.62. Instead the pins became a floor plus a latest run ([ADR-0018](../architecture-decision-log/ADR-0018-critter-stack-floor-and-latest.md)). On 2026-11-17 all 159 tests and the consumer check passed on both 9.44.0 / 6.44.0 / 8.5.3 and 9.62.0 / 6.64.2 / 9.0.0 with no classifier or sync change. The only code change was one test fixture line, so it builds on Alba 8 and 9. Alba 9's breaking changes that touch the harness: the default status expectation is any 2xx, but `WhenHttp` calls `IgnoreStatusCode()` and checks 2xx itself, so it is unaffected. The exceptions moved to `Alba.Exceptions`, but the harness doesn't reference them.
- **P06 String stream ids.** Grew to cover strongly typed ids as well ([PDR-0013](../product-decision-log/PDR-0013-string-and-strongly-typed-stream-ids.md)). A probe on the floor and the latest versions found Marten catches most wrong-kind ids, but `FetchStreamStateAsync(string)` on a Guid store returns null, so the harness checks the id kind itself before any step ([ADR-0019](../architecture-decision-log/ADR-0019-one-stream-key-for-guid-string-and-typed-ids.md)). One internal `StreamKey` kept it to new overloads, with no new steps. The Guid API is unchanged, and all 159 earlier tests passed untouched after the refactor.
- **P07 Ancillary stores.** Grew from a `UseStore<TStore>()` option to `InStore<TStore>()` steps, with several stores per scenario ([PDR-0014](../product-decision-log/PDR-0014-ancillary-document-stores.md)). A probe on the floor and the latest versions found main-store sync never catches up an ancillary store, and the typed `ForceAll…<TStore>` helpers throw unless the store has its own daemon coordinator, so sync runs per store with the same two `CatchUp` paths ([ADR-0020](../architecture-decision-log/ADR-0020-ancillary-stores-per-step-and-synced-together.md)). Marten's `WaitForNonStaleProjectionDataAsync` times out on a store with no events, so `WaitForNonStale` skips those. A no-daemon ancillary apply-error test was dropped: with a second host also running a failing projection, Marten reported the error on only one of them (the effect already noted in `ProjectionErrorTests`). The daemon one, on the poison host, runs first in the same test as the main-store apply error: as a separate test it failed CI whenever it ran second, because the poisoned main store is always in the sync set. Merged, it passed 20 runs on one CPU. All 185 earlier tests passed after the refactor.
- **P12 Error policies, schedules and sagas.** Asked for by Mise (issue #65, its G06 packet). A probe on the floor and the latest versions found three things Wolverine's own tracking gets wrong for these tests: a `ScheduleRetry` holds the session until it times out, an `And(...)` failure event arrives after the dead-letter record ends the session, and `When` loses the session when a cascade fails. So every tracked action now registers its own completion condition and keeps the session through a failure ([ADR-0021](../architecture-decision-log/ADR-0021-send-under-tracking-records-failures.md), [ADR-0022](../architecture-decision-log/ADR-0022-attempts-and-completion-from-tracking-records.md)). All earlier tests passed unchanged. On 2026-12-14 the newest stable releases became Marten 10.1.0 and WolverineFx 7.1.0, where `ExistingStreamIdCollisionException` moved namespace and two tests stopped compiling; they now check the type by name. The full suite (245 tests) passes on the floor and on Marten 10.1.0 / WolverineFx 7.1.0 / Alba 9.0.0.

## v1 build log

The todos that drove v1, from the original plan (`git show 01a7e35:initial-design.md`, section Todos). All done.

| Todo | Done when | Result |
|---|---|---|
| verify-apis | Every Marten/Wolverine/Alba API in the design confirmed for the pinned versions | Done 2026-10-01 via Context7, reflection and a runtime probe. Changed the design in seven places: two-path `CatchUp`, the classifier table, `WolverineFx.RuntimeCompilation`, the `ExecuteAndWaitAsync` lambda cast, `IncludeType` discovery, `ThenPublished` reading `Sent`, `WhenQuery` type-checking the response |
| scaffold | `global.json`, `nuget.config`, central packages, build props/targets, `stylecop.json`, slnx, `justfile`; `just build` green on an empty solution | Done |
| project | Harness (Alba, Marten, WolverineFx only) and test project in the slnx | Done |
| stages | Public API with full XML docs; Target API compiles, misordered chain doesn't, no CS1591 | Done |
| core | Builder, runner, context, tenant helpers, projection sync, classifier, failure formatter | Done |
| steps | Given, When, WhenQuery, stream/appended, throws, published, result steps | Done (appended lives in `StreamAssertionStep` with `StreamScope.Appended`) |
| test-domain | `Widget` aggregate, events, commands, queries, inline and async projections | Done, plus `FailWidgetLater`, `TimeOutWidget`, `RecordTenant`, `UnhandledCommand`, `FindWidget` |
| fixtures | Postgres assembly fixture, per-host schemas, daemon and no-daemon hosts and collections | Done |
| tests | Every case in the design's Tests list, each with `business_value` | Done: 75 tests at v1, green three runs in a row in about 15 s |
| versioning | `GitVersion.yml` and `GitVersion.MsBuild`; informational version `{SemVer}+{ShortSha}` | Done |
| ci | `build.yml` builds, prints SemVer, runs tests, uploads trx | Done |
| docs-reference | `reference/` covers every public member and failure | Done, enforced by `ApiReferenceCoverageTests` |
| docs-how-to | Seven how-to guides, every block backed by a test | Done |
| docs-tutorial | Tutorial backed by tests, walked from a clean clone | Done by tests and CI; not yet by a human reader (P02) |
| docs-explanation | Five explanation pages | Done |
| docs-entry | `docs/index.md`, README, compass check | Done |
| verify | `just build` and `just test` green, CI green | Done (version 0.1.6 at the time) |

After v1 (2026-10-01 to 2026-10-02): portability fix and `HarnessAssertionException` rename (`1e46caa`), scoped `IMessageBus` fix (`b84d1af`), and coverage work driven by dotCover and fault injection (failure, cancellation, guard, daemon-error and snapshot-planning paths).

2026-11-16: project docs moved to PDR/ADR logs, design and this plan ([ADR-0001](../architecture-decision-log/ADR-0001-decision-logs-design-and-plan.md)).
