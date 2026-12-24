# 91 — Repair whispers, invitations and answers in chat and the social window

> **Type:** fix
> **Scope:** `desktop/hud`, `server/parties`
> **Depends on:** none; 90 and 93 edit other windows in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/{Chat,Social,Party,GuildWars,Duels}/**`, `desktop/Carbon.Desktop.Hud/Targeting/PlayerTargetWidget.cs`, `desktop/Carbon.Desktop.Hud/Elements/ChatElement.cs`
> - `desktop/Carbon.Desktop/Gameplay/{Parties,GuildWars,Duels,PlayerTrade}/**`, `desktop/Carbon.Desktop/Gameplay/Input/ChatInput.cs`
> - `desktop/Carbon.Desktop.Networking/{Chat,Social,Parties,Duels,GuildWars}/**`, `desktop/Carbon.Desktop.Abstractions/{Chat,Social}/**`
> - `server/Carbon.Application/Parties/**`, `server/Carbon.Application/Social/**` and `contracts/Carbon.Contracts.Social/**` (only shared lifetimes and refusal reasons)
> - `resources/localization/*.ini`, `docs/chat.md`, `docs/social.md`, `docs/party.md`, `docs/guild-war.md`
> - `tests/**`, `tools/screenshots/**`, `docs/screenshots/**`

## Context

An audit walked through every existing feature as a player, and a second reader tried to refute each finding. These were left standing. Paths and members are from `master` at `6a1dc9de`. Read ADR-058, ADR-060, ADR-084, ADR-097 and ADR-101 first.

## Findings

- Verified: the target frame says Whisper, Add friend and Guild invite are "coming soon" though they work.
- Verified: on the Whisper tab, typing can go to Nearby or to the wrong person, because the target is set only when the tab is chosen (`ChatPanelState.SelectTab`). A private line may become public.
- Verified: a party invitation or a guild war challenge fades with the chat after about 9 seconds and is listed nowhere else.
- Verified: answers to commands and party chat do not appear while a channel tab is chosen (`ChatTabs.Shows`).
- Verified: the Social window shows no result of what is done in it.
- Verified: every party refusal reads the same (`PartyService.RefuseLocked`).
- Verified: expired or answered offers keep live buttons and a badge.
- Verified: Leave, Kick and Promote in the party frame act on one click of an unlabelled button.

## Tasks

1. Correct the labels.
2. Enter on the Whisper tab answers the last person who wrote, or the last one the player wrote to if that is newer, and the target stays fixed while typing. It never falls back to a public channel. Add `/r`.
3. Party and war offers are listed with the other invitations, officers can answer a challenge in the war panel, and a small mark stays while an offer is open.
4. Party lines and answers to the player show on every tab. Unread counts do not change.
5. The Social window shows the latest answer, and a wrong name stays in the field.
6. Party refusals carry a reason in the notice's existing arguments. "Blocked" and "already in a party" read the same (ADR-060 D3).
7. Offers close when they expire or are answered; lifetimes come from one shared constant.
8. The three party actions have labels and ask once; the chat name menu can invite to the party.

## Constraints

- The server decides; the client checks first only to explain. Balance numbers, prices, odds and rewards stay as they are.
- Every text in `vi.ini` and `en.ini`, short, stating a fact. New controls look like their siblings, work with mouse and keyboard, and take part in `CollectFocus`.
- No per-frame allocation: no capturing lambda and no string built each frame.
- Look up a feature's ADR before changing how it works. A finding that turns out wrong is reported and not "fixed".
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] A test shows that no line typed on the Whisper tab can reach a public channel.
- [ ] Tests cover each task, and the PR says which were seen failing without the change.
- [ ] The PR shows real client captures in Vietnamese of what changed on screen, at 1280x720.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New packets, packet layout changes and new enum values.
