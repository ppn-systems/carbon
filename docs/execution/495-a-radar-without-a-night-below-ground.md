# 495 — A radar without a night below ground

> **Type:** fix
> **Scope:** app/hud
> **Depends on:** none. Prompts 460 to 495 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `app/Carbon.App.Hud/Minimap/MinimapRadarWidget.cs`
> - `app/Carbon.App.Hud/Minimap/MinimapDaylight.cs`
> - `tests/desktop/Carbon.Desktop.Tests/MinimapDaylight*Tests.cs`
> - `docs/execution/495-a-radar-without-a-night-below-ground.md`

## Context

In a mine, in the tower and in a rift no sky is seen, yet the radar there darkens and turns blue when it is night outside.

## Findings

- Verified: `MinimapRadarWidget` skips `MinimapDaylight.Tint` and `MinimapDaylight.Wash` only for `Mood.IsSunless`, in two places.
- Verified: `UnderworldMood.IsSunless` follows the depth of the underworld, so a mine, the tower and a rift are not sunless to it.
- Verified: the client tells a place without a sky by `terrain.WorldKind == WorldKind.Dungeon` (`WorldSky`, `GroundSky`, `WeatherPass`).
- To check first: which of the mine, the tower, the rift, the warfield and the underworld have that kind.

## Tasks

1. One rule says whether the radar takes daylight, and both places ask it: no daylight where the world has no sky or the mood is sunless.
2. Tests: a mine at midnight and at noon gives the same tint and wash; a world under the sky still darkens at night; the underworld looks as it does now.

## Constraints

- The clock still shows the hour in a mine, as today. Nothing else on the radar changes.
- Nothing allocates per frame.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] A picture of the radar in a mine at night, before and after, in the PR.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release --filter "FullyQualifiedName~MinimapDaylight"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- The world map, the clock, the light of the world itself.
