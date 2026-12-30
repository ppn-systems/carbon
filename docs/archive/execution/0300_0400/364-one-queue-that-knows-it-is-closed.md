# 364 — One queue that knows it is closed

> **Type:** refactor
> **Scope:** server
> **Depends on:** 359 (merged)
> **ADR:** none (ADR-017 stands)
> **Declared paths:**
> - `server/Carbon.Application/World/{Commands,LuckyWheel,Admin,Tower,WorldChat}/**`, `server/Carbon.Application/World/WorldTickQueue.cs`
> - `server/Carbon.Application/World/Persistence/HeldCommitQueue.cs` (only if it has the same hole)
> - `server/Carbon.Application/World/Hosting/**` (only what builds or closes these queues)
> - `tests/server/**`, `tools/ci/test-seconds.json`

## Context

A request reaches the tick through a queue: the caller waits for a `TaskCompletionSource`, the tick completes it. When a world closes, each queue answers what waits. A request that arrives a moment later was never answered: its handler waited for ever. Prompt 359 repaired this in `WorldCommandQueue`. The same loop stands, each time written anew, in `WorldTickQueue`, `LuckyWheelQueue`, `WorldAdminService`, `TowerKeeperService` and `WorldChatService` (two queues), and there the hole is still open. Some drain a budget taken at the start of the tick, others run until empty, so a flood can hold the tick.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

- **D1. One type.** A generic queue of requests with an answer: submit from any thread, drain by the tick with a budget taken when it starts, close with a refusal. After the close every request, waiting or late, gets that refusal; none is lost between the two. A failing request faults its own caller only. Continuations never run under the world lock.
- **D2. The limit of waiting requests stays where it is.** Queues that refuse a connection with too many waiting (`WaitingRequests`) keep doing so, with the answer they give today; the type takes the limit as a part, it does not know what a connection is unless every user of it does.
- **D3. All six use it.** The services that hold a queue keep their rules and lose their loops. A queue whose loop differs for a reason keeps the difference as a parameter, or stays apart with the reason in its summary.
- **D4. Money is not lost.** For the tower's payments and the chat's fees, show what the caller does on the refusal: nothing is taken and nothing is promised. Where a refusal after the close would lose something already earned, say so and hold it as ADR-138 does; do not only answer.
- **D5. A guard.** A `ConcurrentQueue` of pending answers outside this type fails an architecture test, with the remedy in the message.

## Tasks

1. A test for each queue that fails on master: a request after the close is answered.
2. The type with its own tests, one of them two threads racing submit against close many times.
3. Move the six, one commit each. Measure allocations of a command before and after (the existing budget test).

## Constraints

- No allocation more than today for a command, none on a tick without requests.
- ADR-111: one responsibility per class, at most seven constructor parameters, a partial file is not a split.
- No wire change.

## Definition of done

- One loop in the code base drains requests with answers. The guard, the Host suite and `Carbon.Architecture.Tests` are green.
- The pull request gives lines before and after, and the answer each caller gives its player after a close.

## Verification

- `tools/ci/verify.sh --merge-master`

## Out of scope

- Queues without an answer (moves, announcements, saves).
