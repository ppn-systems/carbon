# 84 — Deliver entity updates of large crowds over UDP

> **Type:** fix
> **Scope:** `server/host`
> **Depends on:** none; 79, 80 and 82 edit `server/Carbon.Application/World` in parallel
> **Declared paths:**
> - `server/Carbon.Host/Networking/**`
> - `tests/server/**`

## Context

An audit of the existing features found that a player who sees many moving entities may get no movement updates at all. Read `carbon-network` and `performance-aot` first.

## Findings

- Verified: `WorldOutboundSink.SendEntityDeltaBatch` puts every changed row of a tick into one `EntityDeltaBatch` and sends it as one `UnreliableSequenced` datagram. Nothing caps the rows: `AoiReplicator.ReplicateTo` does not either.
- Verified: a failed send is logged at debug level only (`LogSendFailure`).
- Suspected: Nalix refuses an unfragmented message above `DatagramEngine.MaxUnfragmentedMessageSize` (1,148 bytes by the audit's reading). A batch has a head of about 58 bytes and 34 per row, so from 33 changed rows on the whole batch is lost, with the observer's own position and input acknowledgement.

## Tasks

1. Prove the failure first with a test through the real datagram transport: 60 changed entities in one tick reach the client. See it fail on `master`. If it does not fail, stop and report that in a blocker issue.
2. Split a batch for a datagram into slices that fit the transport's own limit, taken from Nalix and not copied as a number. Each slice carries the same tick, acknowledgement and own position. All slices of a tick arrive under `UnreliableSequenced` when sent in order; test that the client applies all of them.
3. Stream observers keep one packet per tick.
4. Look for the same fault in every other datagram the server sends, and fix those with the same rule.
5. A send that fails for size is a programming error: log it as a warning, at most once per packet type and minute.

## Constraints

- No packet layout change and no allocation per tick in steady state; extend the existing allocation tests to several slices.
- Rows keep their order. A batch that fits stays one datagram with identical bytes.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Tests at 1, 32, 33, 60 and 200 rows, and the PR says which were seen failing without the change.
- [ ] The PR gives datagrams and bytes per tick at 50 and 200 visible movers.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Smaller rows or a new wire layout.
