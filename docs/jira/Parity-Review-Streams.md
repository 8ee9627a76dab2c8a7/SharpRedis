# Stream Parity Review — Redis C / Garnet

This checklist is used per stream story before closure.

## Scope
- A1 (XRANGE COUNT)
- A2 (XREAD COUNT/BLOCK)
- A3 (Stream ID boundary/error parity)

## Review Matrix

| Story | Scenario | Current Behavior | Redis C Expected | Garnet Expected | Parity Status | Notes |
|---|---|---|---|---|---|---|
| A1 | `XRANGE key - +` | Pending verification | Range inclusive, ordered | Equivalent ordered range | TODO | |
| A1 | `XRANGE key - + COUNT n` | Pending verification | Return first n entries after filter | Equivalent | TODO | |
| A1 | Invalid COUNT | Pending verification | Error/validation behavior | Equivalent | TODO | |
| A2 | `XREAD STREAMS key id` | Pending verification | Non-blocking read after id | Equivalent | TODO | |
| A2 | `XREAD COUNT n STREAMS ...` | Pending verification | Per-stream limit behavior | Equivalent | TODO | |
| A2 | `XREAD BLOCK ms STREAMS ...` | Pending verification | Wait until timeout/new data | Equivalent | TODO | |
| A2 | `XREAD BLOCK 0 STREAMS ...` | Pending verification | Block indefinitely (until data/cancel) | Equivalent | TODO | |
| A3 | ID parse malformed | Pending verification | Deterministic ERR | Equivalent | TODO | |
| A3 | Special IDs (`-`, `+`, `0-0`, `*`, `ms-*`) | Pending verification | Redis-defined semantics | Equivalent | TODO | |

## Evidence Requirements
- Link failing/passing tests for each row.
- Capture exact command + exact RESP response sample.
- Record divergence decisions with rationale and follow-up ticket.

## Story Exit Rule
A stream story cannot be closed until all its relevant matrix rows are set to:
- **MATCHED** or
- **KNOWN DEVIATION** (with approved follow-up issue).
