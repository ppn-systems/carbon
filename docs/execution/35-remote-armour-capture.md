# 35 — Capture another player's forged and enchanted armour in a real frame

> **Type:** test
> **Scope:** `tools/screenshots`
> **Depends on:** none (runs in parallel with 32, 34 and 36)
> **Declared paths:**
> - `tools/screenshots/**`
> - `docs/screenshots/**`

## Context

Issue 279 asks for proof that the client draws the forge sheen and enchant aura of another player's armour (ADR-055). Unit tests cover the data, but nobody has seen the frame.

## Findings

- Verified: the tooling asked for in the issue exists. `CARBON_DEBUG_ARMOR_FX=level:lines` seeds the armour, `CARBON_COMPANION=1` logs in a second client, and `scenarios.txt` has the `armour_fx_remote` scenario.
- Verified: a comment on the issue says the scenario never ran, because the container had no GLFW and `apt-get install libglfw3` failed.
- Suspected: `apt` still fails here. The NuGet packages behind Silk.NET windowing may already bring a native GLFW library for Linux; check the restored packages and the tool's output folder first.

## Tasks

1. Get `capture.sh` to run the `armour_fx_remote` scenario in this environment.
2. Adjust the scenario's spawn, walk or timing until both players stand clear of each other in the frame and the other player's effects can be seen.
3. Capture the same view with unforged armour as a comparison, as a scenario of its own.
4. Store both images as PNG in `docs/screenshots/` and show them in the PR.
5. Correct `tools/screenshots/README.md` where the requirements or variables differ from what you found. It does not describe `CARBON_DEBUG_ARMOR_FX` or `CARBON_COMPANION` yet.

## Constraints

- The images come from the real client against the real host. Never compose, edit or simulate them. If the client cannot run here, open a blocker with the exact error.
- Look at each image before you report it. Wrong result to avoid: a picture of the local player's own effects, or one in which the companion is off screen.
- If the effects are not drawn, that is a finding for the PR and a new issue. Do not fix rendering here.
- Take native libraries only from NuGet packages or the distribution's archive.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `tools/screenshots/capture.sh <dir> '^armour_fx'` produces every matching PNG in one run.
- [ ] The PR shows both images and says for each effect, sheen and aura, whether it is visible on the other player.
- [ ] `tools/screenshots/smoke.sh` passes.
- [ ] The README names what the scenario needs.

## Verification

```bash
tools/screenshots/capture.sh /tmp/shots '^armour_fx'
SKIP_BUILD=1 tools/screenshots/smoke.sh
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Changes to rendering, replication or the debug overrides of the host.
