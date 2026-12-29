# 387 — A fish that fights

> **Type:** feat
> **Scope:** fishing: what happens between the strike and the catch
> **Depends on:** none; 388 builds on it
> **ADR:** 208, amends ADR-083 (its first rejected alternative, D1, D2, D8) and ADR-153 (D1 to D3, D8). The owner approved these decisions on 2026-12-28, so its status is Accepted
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `tests/**`
> - `tools/balance-sim/**`
> - `tools/screenshots/**`
> - `tools/worldgen-preview/**`
> - `tools/ci/test-seconds.json`
> - `docs/adr/**`
> - `docs/world/**`
> - `docs/gameplay/**`
> - `docs/technical/**`
> - `docs/balance/**`
> - `docs/art/**`
> - `docs/screenshots/**`
> - `docs/README.md`
> - `docs/archive/**`
> - `docs/execution/**`

## Context

Today a click within the reel window lands the fish at once. The owner wants a contest: a fish mark runs up and down a track, the player keeps a moving zone over it, and a gauge fills or drains until the fish is landed or gone. ADR-083 rejected such a contest because it would trust the client or stutter with latency. The decisions below answer both.

## Findings

- Verified: `FishingLines` owns the running line, `FishingReel` judges the strike, `FishLanding` rolls the species through `BitingFish` only when landing, and `FishingLine` is a struct on `PlayerState.Fishing`. `LineNews` is the one place that decides who is told what.
- Verified: the world ticks at 30 per second (`FixedTickClock.WorldTickRate`).
- Verified: `FishingSession.TryAct` sends a reel on every primary press while `FishingView.IsActive`. The contest needs pressed and released, not presses.
- Verified: the `carbon-packets` skill forbids a gameplay seed in a packet, so the client cannot be given one to work out the path.
- Verified: `FishingRewardModel.CastsPerHour` counts the wait plus one second. `FishingTableTests` holds fishing between 18 % and 50 % of hunting gold in every band, and measured shares are 20 % to 28 %. A contest of several seconds pushes them under 18 % unless prices follow.
- Suspected: the client can run a fixed 30 per second step of its own for the contest whatever the frame rate. Check how prediction does it.

## Decisions

- **D1, the loop.** Cast, wait, bite, strike inside the window as today. A good strike starts the contest instead of landing the fish. The species is rolled at the strike and stays on the server.
- **D2, the contest.** A vertical track. Holding the primary action drives the zone up with growing speed, letting go lets it fall, and it bounces softly at the bottom. The gauge starts at about a third, fills while the zone covers the mark and drains while it does not. Full lands the fish, empty loses it. For the first second it does not drain.
- **D3, one rule on both sides.** A pure, allocation-free, deterministic rule in `engine/` steps the contest 30 times a second from the start values and one bit per step (held or not). The client plays it at once from its own input, so latency is never felt. It sends its bits in small batches several times a second; the server replays them with the same rule and alone decides. The client never states a result and shows none before the server's word.
- **D4, the path is sent, not a seed.** At the start the server sends the fish's moves for the longest possible contest (a bounded array of rows), the size of the zone and the rates. It does not send the species, its rarity or a seed.
- **D5, pace.** The server refuses steps that run ahead of the time passed since the start by more than half a second. A client that falls more than three seconds behind loses the fish. A contest has a longest duration and then is lost. So nobody can pause to think, and nobody lands a fish faster than the rule allows.
- **D6, difficulty.** `fishing.json` gives each fish a `difficulty` (1 to 100) and a `temperament`: calm, darting, diving, rising or wild. Difficulty makes moves longer, faster and closer together. A better rod gives a larger zone. A minnow is easy on the first try with the wooden rod; an oarfish is hard with the best one.
- **D7, what breaks it.** What breaks a line today, a hit included. The world does not pause.
- **D8, perfect.** A contest in which the zone never left the mark is perfect. The rule reports it, the catch push carries it and the catch plate says it. It pays nothing yet.
- **D9, the picture.** The track stands beside the hero, clear of the bottom bars and inside the screen at every UI scale, in the pixel style of the HUD: track, zone, fish mark, gauge that changes colour. Zone and mark move smoothly between steps. The rod bends and the line trembles with the contest, with sounds for reeling, slipping, landing and losing from what the audio already has or generates. Reduce Motion stops shaking only. Mouse, keyboard and pad all play it, and a press during it never casts, swings or walks.
- **D10, others.** `SeenCast` gains a value for a running contest: they see the rod bend and the water break, not the gauge. It is told only after the strike, so ADR-153's rule about the bite stands. A catch or loss after it is not preceded by the played bite. Who arrives late sees the right state.
- **D11, gold.** The model counts the time of the contest: the upper limit of 50 % with the shortest possible contest, the lower limit of 18 % with a typical one. Tune fish prices until both hold and cooking still earns no more than selling raw. Do not loosen the tests.
- **Wire.** C2S `PlayFishFight` `0x6084` (answered as the packet skill demands), S2C `FishFightStartedEvent` `0x6882`, new values of `FishingPhase` and `SeenCast`.

## Constraints

- Name no other game anywhere: code, comments, documents, ADR, commits, PR, issues. The owner asked for this.
- Declared paths are wide because the feature crosses every layer. Touch only what the decisions need.
- Texts in `en.ini` and `vi.ini`, both natural to a player.
- Wrong result 1: the client reports "landed". A changed client would then land everything.
- Wrong result 2: the server simulates from input that arrives in real time and corrects the client. It stutters at 150 ms.
- Wrong result 3: two implementations of the rule. There is one, in `engine/`.
- Wrong result 4: floating point that differs between machines. Use integers or the arithmetic the shared simulation already relies on, and prove it with a recorded contest.
- The step runs on the tick: no allocation in steady state.

## Definition of done

- [ ] ADR-208 is written, linked from ADR-083 and ADR-153, and `docs/world/fishing.md` tells the new flow.
- [ ] Engine tests: a recorded contest gives the same end step by step; covering the mark always wins; never pressing loses; the zone respects the track; a perfect contest is reported only when the mark was never left.
- [ ] A test plays every fish with the least rod that catches it, by a simple player with a human reaction delay, and shows that the easiest are won nearly always and the hardest sometimes.
- [ ] Server tests: batches that are honest, too early, late, too long, malformed, after the end and without a contest; a hit during it; leaving during it; the species is in no message before the landing.
- [ ] A client test at 200 ms latency with jitter: the picture never jumps back and the end matches the server.
- [ ] `FishingTableTests` and the balance report hold with the contest's time, `docs/balance/` regenerated.
- [ ] Captures of the contest: early, near the catch, near the loss, on a small window, and as an onlooker sees it.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Weight, bait, rubbish and new species (388).
- Rod attachments, a fishing level and treasure during the contest.
