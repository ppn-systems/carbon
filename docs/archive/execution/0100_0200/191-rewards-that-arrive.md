# 191 — Rewards that arrive: a full wallet, a dead claimant, a board that says why

> **Type:** fix
> **Scope:** `server`, `contracts`, `desktop`
> **Depends on:** 129 (the base of this branch already holds its approved head)
> **ADR:** none new; ADR-120 gets one paragraph about a full wallet
> **Declared paths:**
> - `server/Carbon.Application/World/Bounties/**`
> - `server/Carbon.Application/World/Quests/**`
> - `server/Carbon.Application/World/WorldBoss/**`
> - `server/Carbon.Application/World/Rift/**`
> - `server/Carbon.Application/World/Commands/**`
> - `server/Carbon.Handlers/Items/ItemHandlers.Bounty.cs`
> - `contracts/Carbon.Contracts.Social/SystemNoticeKind.cs`
> - `desktop/Carbon.Desktop.Networking/Bounties/**`
> - `desktop/Carbon.Desktop.Hud/Bounties/**`
> - `resources/localization/*.ini`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/adr/ADR-120-*.md`
> - `docs/**` (only the pages that describe bounties, quests, the world boss or rifts)

## Context

Found by reading master `251f5e3d`, not by playing. Check each statement before you act on it, and write the failing test first. A statement that proves wrong is dropped, and the pull request says why.

1. **Money that does not fit is lost without a word.** A wallet holds at most 2,000,000,000 gold and 1,000,000 diamonds. The tower, the auction, the mail and the lucky wheel refuse when the money does not fit. The others do not:
   - `WorldBossService.PayWorldBossClaimsLocked` removes the claim first; `PayWorldBossShareLocked` then skips the gold when `CanReceive` says no, and the status shows it as paid.
   - `WorldBountyCoordinator.GrantBountyRewardsLocked` ignores a refused `TryCredit`; the contract is spent, the material is taken, and the notice names gold or diamonds that never came.
   - `QuestService.TryTurnInQuest` closes the quest and drops the gold.
   - `RiftService.CompleteRiftLocked` records the clear with a daily limit of 0: no gold, no shards of a paid clear and no notice, while a spent limit does send one.
2. **Bounties change the world outside the tick.** `SubmitBountyActionAsync` accepts, abandons and claims on the thread of the request. Core rule 8 and ADR-017 want such a change in the command queue. Nothing asks whether the player is dead: `WorldCommandExecutor` refuses every command of a dead player except the one to stand up, but this way passes it by. A player who dies beside the board can claim.
3. **The board is silent when it refuses.** The server answers `OutOfRange` or `Conflict` together with the entries, and `BountySession.OnStatus` looks at the status only when no entries came. Open the board, step five tiles away, press Accept: nothing happens and nothing is said.
4. **Two ledgers after a start.** `RiftService.RiftLedger` is made with `??=` on first use, and request threads read it outside the world lock (`WorldDirectory.Rift.cs`, `AuthoritativeWorld.Features.cs`). Two first readers can each get one.
5. **A dead path.** Without a rift store a cleared run pays nobody and its members leave as `Disconnected`. The server always passes a store.
6. **A comment that misleads.** `BossClaimBoard` says that no other lock follows its gate; paying takes `BountyProgressBook.Gate` inside it.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **One rule: money of a reward is never dropped.** How it is kept depends on who began it.
  - What the player asks for, a bounty claim or a quest turned in, is **refused**: the answer is `Conflict`, a notice names what does not fit, and nothing has changed, neither the material, nor the contract, nor the bag. The player can ask again. Gold and diamonds are both asked before anything is taken.
  - What comes by itself **waits**. The gold of a rift goes the way the gold of an absent member already goes (`RiftPayouts`); the clear counts, the day's reward is used and the shards arrive. The claim of a world boss stays on the board, as it does for a player in the arena, and is rolled once, at the moment it is paid. The player is told once and not at every tick.
- **The notice** is `SystemNoticeKind.WalletFull = 107`, arguments: the currency (`gold` or `diamond`) and the amount. 106 belongs to the open branch of prompt 137; leave the gap when it is not on master yet. The texts in `en.ini` and `vi.ini` say what to do: make room, then claim again, or that the money comes as soon as there is room.
- **Accept, abandon and claim are commands of the world**, like every other action (`WorldCommandKind`, next free number 130), with the checks every command gets. Asking for the board stays a read. Writing to the store stays off the tick, as it is.
- **The board says why.** `BountySession` keeps the last refusal, and the window shows it in the place and the way its neighbours do (the tower's window is the model): too far away, not possible now, no room for the money. The text goes when the next answer arrives. No new packet: `BountyStatusSync.Status` already carries it.
- **The rift store is required** by the constructor, the ledger is made there, and the path without a store goes.
- The comment of `BossClaimBoard` states the order the code has.
- No other reward changes, no number is balanced anew.

## Tasks

1. For point 1 write one test per reward that fails today, then the rule. Where two of the four need the same few lines, they share one small type; it knows the wallet and the notice and nothing about bosses or quests.
2. The commands, then the board's words, then the ledger.
3. ADR-120: one paragraph, dated, under its decision about the paid clear. The gameplay pages that describe the four rewards say what a full wallet does.
4. One capture of the board with a refusal in Vietnamese and one in English at High, looked at with the Read tool; add them to `docs/screenshots/rewards-that-arrive/` as JPEG of at most 200 KB.

## Tests

- Wallet one coin below the cap, for each reward: the bounty keeps contract and material and can be claimed after spending; the quest stays open and pays later; the rift pays shards at once and the gold after spending, once; the boss's claim stays, pays once after spending, and its roll happens once.
- The notice arrives once per reward, not once per tick, also after a change of world.
- A dead player who claims, accepts or abandons is refused, and nothing changes; a claim that arrives in the same tick as the death follows the order of the queue.
- Two claims of one contract in one tick pay once.
- The board shows the refusal and forgets it with the next good answer.
- Two threads that ask for the ledger of a new world get the same one.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). A rule stands in one place; no forwarding member, no fallback for an older version.
- No allocation per tick while no reward waits.
- Zero warnings and no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- `IsNearBountyBoardLocked` and its reach belong to prompt 193: leave them as they are. Prompt 129 is approved and waits for its merge; keep your edits in `QuestService` small. Prompt 173 is open and edits `RiftService` and `BountySession`: small edits there too.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every point of the context has a test that failed before its fix, or a line in the pull request that says why it was wrong.
- [ ] `grep -rn "TryCredit" server/Carbon.Application` shows no place left whose refusal is ignored; the pull request lists the places and what each does with a refusal.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The caps themselves, the sizes of rewards and the daily limits.
- Splitting `WorldBountyCoordinator`, `WorldBossService` and `RiftService`: prompts of their own follow.
- Gold that lies on the ground.
