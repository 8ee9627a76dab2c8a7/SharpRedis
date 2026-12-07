# Jira Stories — Finalization Backlog

Template fields used in each story:
- Goal
- Scope
- Technical Tasks
- Acceptance Criteria
- Test Coverage
- Reference Alignment
- Risk
- Estimate

---

## A1 — XRANGE COUNT semantics
**Goal**: Implement and validate `COUNT` in `XRANGE` execution.

**Scope**: `XRangeCommandHandler` and command validation path.

**Technical Tasks**
1. Apply count truncation after range filtering.
2. Define behavior for omitted/invalid/zero/negative count.
3. Preserve entry ordering and RESP shape.

**Acceptance Criteria**
- `XRANGE key - + COUNT 2` returns exactly 2 entries.
- `XRANGE key - +` behavior remains unchanged.
- Invalid count path returns deterministic error response.

**Test Coverage**
- Unit tests for count limits and invalid count inputs.
- RESP integration test for response shape.

**Reference Alignment**
- Redis C stream command semantics.
- Garnet stream range behavior.

**Risk**: Low  
**Estimate**: S

---

## A2 — XREAD execution semantics for COUNT and BLOCK
**Goal**: Align `XREAD` handler behavior with parser and protocol.

**Scope**: `XReadCommandHandler`, potential waiting logic integration.

**Technical Tasks**
1. Enforce `Count` per stream request.
2. Implement `BlockMs` semantics (`0` indefinite wait with cancellation).
3. Ensure non-blocking default remains stable.

**Acceptance Criteria**
- `XREAD COUNT n STREAMS ...` truncates correctly.
- `XREAD BLOCK ms ...` waits until new data or timeout.
- `XREAD BLOCK 0 ...` is cancellation-driven for completion.

**Test Coverage**
- Unit tests for count handling.
- Integration tests for block timeout/unblock-on-write.
- Concurrency tests producer/consumer race scenarios.

**Reference Alignment**
- Redis C blocking read semantics.
- Garnet behavior for blocking stream reads.

**Risk**: Medium  
**Estimate**: L

---

## A3 — Stream ID boundary/error parity
**Goal**: Normalize stream ID parsing/validation and error behavior.

**Scope**: `StreamEntryId`, stream handlers that consume IDs.

**Technical Tasks**
1. Validate malformed format handling.
2. Verify special IDs (`-`, `+`, `0-0`, `*`, `ms-*`).
3. Confirm monotonic constraints and consistent errors.

**Acceptance Criteria**
- Malformed IDs produce deterministic RESP errors.
- Boundary IDs are interpreted consistently across commands.

**Test Coverage**
- Unit matrix for parsing and creation.
- Handler tests for invalid ID scenarios.

**Reference Alignment**
- Redis C stream ID behavior.
- Garnet stream ID compatibility.

**Risk**: Medium  
**Estimate**: M

---

## B1 — CommandFactory modularization
**Goal**: Reduce parsing complexity and improve extension safety.

**Scope**: `CommandFactory` and helper parsers by command family.

**Technical Tasks**
1. Split parsing into cohesive methods/components.
2. Keep single dispatch entry with explicit command map.
3. Add keyword/order validation for complex commands.

**Acceptance Criteria**
- Parsing complexity reduced and easier to maintain.
- Existing command behavior preserved.

**Test Coverage**
- Parser unit tests per command family.

**Reference Alignment**
- StackExchange.Redis C# ergonomics (where relevant).

**Risk**: Medium  
**Estimate**: M

---

## B2 — Command contract consistency pass
**Goal**: Make DTO contracts explicit and null-safe.

**Scope**: command classes and handler assumptions.

**Technical Tasks**
1. Replace avoidable nullable fields by required fields.
2. Remove dead/commented contract code.
3. Reduce null-forgiveness in handlers.

**Acceptance Criteria**
- Contract is explicit and compiler-assisted.
- No ambiguity in required command fields.

**Test Coverage**
- Unit tests for command creation preconditions.

**Reference Alignment**
- Project architecture guidelines.

**Risk**: Low  
**Estimate**: S/M

---

## B3 — Dispatcher diagnostics and failure policy
**Goal**: Improve observability and deterministic failure behavior.

**Scope**: `CommandDispatcher` resolution and unknown command path.

**Technical Tasks**
1. Standardize logs (command, args count, connection id).
2. Define exception-to-RESP mapping policy.
3. Ensure missing-handler path is explicit and tested.

**Acceptance Criteria**
- Unknown command path is deterministic and observable.

**Test Coverage**
- Unit tests for missing handler and unknown command scenarios.

**Reference Alignment**
- Redis unknown command error shape.

**Risk**: Low  
**Estimate**: S

---

## C1 — RESP formatter allocation reduction
**Goal**: Remove repeated-concat allocation pattern in `RespFormatter.Array`.

**Scope**: `RespFormatter` hot path.

**Technical Tasks**
1. Replace `+=` loop with single-pass concatenation strategy.
2. Validate nested arrays still serialize identically.

**Acceptance Criteria**
- Byte-equivalent RESP output to baseline.
- Allocation profile improves on large arrays.

**Test Coverage**
- Golden tests for RESP serialization.
- Optional microbenchmark.

**Reference Alignment**
- Allocation discipline principles (Stephen Toub style).

**Risk**: Low  
**Estimate**: S

---

## C2 — Stream response formatting dedup + efficiency
**Goal**: Remove duplication and reduce temp allocations in stream handlers.

**Scope**: `XReadCommandHandler`, `XRangeCommandHandler`, optional formatter helper.

**Technical Tasks**
1. Extract shared stream entry RESP formatter.
2. Reduce repeated LINQ materialization where possible.

**Acceptance Criteria**
- Shared formatting primitive in one place.
- Output remains unchanged.

**Test Coverage**
- Integration tests to assert payload identity.
- Perf smoke tests over large stream results.

**Reference Alignment**
- Redis/Garnet stream result shape.

**Risk**: Medium  
**Estimate**: M

---

## C3 — Stream lock/read path review
**Goal**: Validate lock behavior and snapshot semantics under contention.

**Scope**: `StreamData` accessors and read methods.

**Technical Tasks**
1. Verify lock lifetime and returned object safety.
2. Validate concurrent read/write behavior under load.
3. Document complexity and lock guarantees.

**Acceptance Criteria**
- No concurrency correctness issues found in stress tests.

**Test Coverage**
- Parallel read/write stress test suite.

**Reference Alignment**
- In-memory stream store correctness expectations.

**Risk**: Medium  
**Estimate**: M

---

## D1 — Handler unit test suite foundation
**Goal**: Add baseline unit tests for all command handlers.

**Scope**: success and error paths.

**Technical Tasks**
1. Establish test project organization by handler domain.
2. Add reusable fixtures/stubs for context/storage.
3. Cover success + validation errors for each handler.

**Acceptance Criteria**
- Every handler has baseline unit coverage.

**Test Coverage**
- Unit tests only.

**Reference Alignment**
- Internal quality objectives.

**Risk**: Medium  
**Estimate**: M

---

## D2 — RESP integration test suite
**Goal**: Validate command pipeline output contracts end-to-end.

**Scope**: command parse -> dispatch -> handler -> RESP output.

**Technical Tasks**
1. Build integration harness for command payload execution.
2. Add golden response assertions for key/stream commands.

**Acceptance Criteria**
- Protocol contracts captured and reproducible in CI.

**Test Coverage**
- Integration tests with representative command matrix.

**Reference Alignment**
- Redis protocol framing expectations.

**Risk**: Medium  
**Estimate**: M/L

---

## D3 — Stream concurrency test matrix
**Goal**: Prove stream correctness under concurrent access patterns.

**Scope**: stream add/read/range interactions.

**Technical Tasks**
1. Define deterministic producer/consumer scenarios.
2. Assert monotonic IDs and visibility correctness.
3. Ensure tests are stable across repeated runs.

**Acceptance Criteria**
- Stress test suite stable and non-flaky.

**Test Coverage**
- Dedicated concurrency test project segment.

**Reference Alignment**
- Redis/Garnet stream behavior under concurrency.

**Risk**: High  
**Estimate**: L

---

## D4 — CI quality gates
**Goal**: Block regressions via enforced pipeline gates.

**Scope**: build, unit, integration (and optional perf smoke).

**Technical Tasks**
1. Define required CI checks for pull requests.
2. Fail merge on build/test failure.
3. Publish test artifacts.

**Acceptance Criteria**
- No merge without passing required checks.

**Test Coverage**
- CI executes all configured test suites.

**Reference Alignment**
- Team quality and release practices.

**Risk**: Low  
**Estimate**: S

---

## E1 — Logging policy normalization
**Goal**: Make logs consistent, low-noise, and operationally useful.

**Scope**: dispatcher, handlers, replication path.

**Technical Tasks**
1. Standardize message templates.
2. Define log level policy by path.
3. Add consistent contextual fields.

**Acceptance Criteria**
- Logs are coherent and queryable across flows.

**Test Coverage**
- Targeted unit checks for critical log paths where practical.

**Reference Alignment**
- Production observability best practices.

**Risk**: Low  
**Estimate**: S/M

---

## E2 — Exception and RESP error policy
**Goal**: Distinguish user input errors vs internal failures cleanly.

**Scope**: command pipeline exception handling boundaries.

**Technical Tasks**
1. Map expected validation errors to RESP `-ERR`.
2. Preserve internal diagnostic details in logs.
3. Prevent unhandled exceptions from malformed client input.

**Acceptance Criteria**
- Pipeline remains stable on malformed input.

**Test Coverage**
- Unit/integration tests for error paths.

**Reference Alignment**
- Redis error response conventions.

**Risk**: Medium  
**Estimate**: M

---

## E3 — Lifecycle and disposal hardening
**Goal**: Validate startup/shutdown cleanliness and resource ownership.

**Scope**: storage, stream locks, connection/replication service lifecycles.

**Technical Tasks**
1. Audit disposal ownership and call sites.
2. Add shutdown integration checks.
3. Detect resource leak regressions.

**Acceptance Criteria**
- Clean stop/start cycles with no leak signals.

**Test Coverage**
- Lifecycle integration tests.

**Reference Alignment**
- .NET host lifecycle and disposal best practices.

**Risk**: Medium  
**Estimate**: M
