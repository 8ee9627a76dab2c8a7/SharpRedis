# Delivery Waves — Prioritized Execution Plan

## Priority Rule
1. Protocol correctness first
2. Matching automated tests in same wave
3. Then architecture/performance refinements
4. Production hardening after behavioral stability

---

## Wave 1 — Protocol Correctness + Test Baseline (Start Here)
**Stories**: A1, A2, A3, D1, D2

### Execution Order
1. **A1** XRANGE COUNT semantics
2. **A3** Stream ID boundary/error parity
3. **A2** XREAD COUNT/BLOCK execution semantics
4. **D1** Handler unit test suite foundation
5. **D2** RESP integration suite

### Entry Criteria
- Build currently green.
- CQRS handler base migration complete.

### Exit Criteria
- All Wave 1 stories merged.
- Unit + integration tests green in CI.
- Stream command behavior validated against Redis C/Garnet references.

### Notes
- Keep protocol behavior and tests in same PR series where possible.
- Prefer deterministic integration fixtures for stream command outputs.

---

## Wave 2 — Performance + Architecture
**Stories**: C1, C2, B1, B2, C3

### Execution Order
1. **C1** RESP formatter allocation reduction
2. **C2** Stream formatting dedup + efficiency
3. **B1** CommandFactory modularization
4. **B2** Contract consistency pass
5. **C3** Stream lock/read path review

### Exit Criteria
- No protocol regressions from Wave 1.
- Allocation-focused optimizations validated by tests/perf smoke checks.

---

## Wave 3 — Hardening + Governance
**Stories**: B3, D3, D4, E1, E2, E3

### Execution Order
1. **B3** Dispatcher diagnostics/failure policy
2. **D3** Stream concurrency matrix
3. **D4** CI quality gates
4. **E1** Logging normalization
5. **E2** Exception/RESP error policy
6. **E3** Lifecycle/disposal hardening

### Exit Criteria
- CI-required checks enforced.
- Concurrency and lifecycle reliability evidence available.
- Release-readiness summary completed.

---

## Global Definition of Done
- Build green
- Required tests green (unit + integration + concurrency where applicable)
- Redis C / Garnet alignment reviewed and captured in story notes
- No unresolved critical defects in command pipeline
