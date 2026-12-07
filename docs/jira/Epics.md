# Jira Epics — Finalization Backlog

## EPIC-A — Protocol Correctness (Redis Parity)
**Outcome**: Command behavior is protocol-correct and aligned with Redis C / Garnet references.

**Scope**
- Stream command semantics (`XADD`, `XRANGE`, `XREAD`)
- Error contracts and argument validation
- Boundary handling for stream IDs and ranges

**Definition of Done**
- Protocol-level acceptance tests pass
- RESP outputs match expected contract for covered cases
- Edge-case matrix validated

---

## EPIC-B — Architecture & Modularity Hardening
**Outcome**: Parsing/dispatch/handler architecture remains extensible, testable, and coherent.

**Scope**
- Command parsing modularization
- Command DTO contract consistency
- Dispatcher failure policy and diagnostics

**Definition of Done**
- Lower complexity in command parsing code
- Reduced nullability ambiguity in command flow
- Deterministic error handling path

---

## EPIC-C — Performance & Allocation Discipline
**Outcome**: Hot paths reduce avoidable allocations and improve throughput predictability.

**Scope**
- RESP formatting efficiency
- Stream read/format pipelines
- Lock-bound access patterns in stream storage

**Definition of Done**
- Allocation-heavy patterns removed from hot paths
- Micro/targeted perf checks available
- No protocol regressions

---

## EPIC-D — Test Infrastructure & Quality Gates
**Outcome**: Robust automated test safety net for unit, integration, and concurrency concerns.

**Scope**
- Handler unit tests
- RESP integration tests
- Stream concurrency test matrix
- CI merge gates

**Definition of Done**
- Build + tests required in CI
- Stable and repeatable test suites
- Coverage for critical command paths

---

## EPIC-E — Production Hardening & Observability
**Outcome**: Runtime behavior is diagnosable, resilient, and lifecycle-safe.

**Scope**
- Logging policy normalization
- Exception/error envelope policy
- Disposal/shutdown lifecycle checks

**Definition of Done**
- Actionable logs in operational flows
- Malformed input does not destabilize pipeline
- Start/stop lifecycle checks pass
