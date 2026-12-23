# 36 — Replace the placeholder music with dedicated CC0 tracks

> **Type:** feat
> **Scope:** `resources/audio`
> **Depends on:** none (runs in parallel with 32, 34 and 35)
> **Declared paths:**
> - `resources/audio/**`
> - `tools/audio/**`
> - `docs/audio.md`
> - `tests/graphics/Carbon.Graphics.Audio.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/AudioSettingsAndDirectorTests.cs`

## Context

Issue 292: the shipped music is a small set of action chiptunes, and the night tracks are slowed copies of the day tracks. The game is a dark fantasy RPG. The owner leaves the choice of tracks to you, listens to them in the PR and merges it.

## Findings

- Verified: 13 music cues in `audio.json` each point to one file: `music_menu`, `music_town`, `music_temperate`, `music_arid` and `music_cold` with a day and a night cue each, `music_volcanic`, `music_calm_night`, `music_combat`, `music_boss` and `music_death_sting`. Dungeons use `music_calm_night`.
- Verified: `docs/audio.md` describes the format, the attribution line and the mastering pass. `Carbon.Graphics.Audio.Tests` requires a CC0 attribution for every file.
- Verified: opengameart.org and freepd.com answer from this environment.

## Tasks

1. Give every cue above a fitting dedicated track. No track is a processed copy of another, and night differs from day in mood.
2. Master the new files with `tools/audio/master_audio.py`. Loops have no audible or measurable seam.
3. Update `ATTRIBUTION.txt`, `docs/audio.md` and `build_audio_assets.py`, so that a later run of the script does not bring the placeholders back.
4. Remove files that no cue uses any more.

## Constraints

- CC0 1.0 only, stated by the author on the track's own page. No CC-BY, no "royalty free", no licence taken from a search result or a re-upload, and no AI-generated or ripped music. When in doubt, leave the track out.
- Wrong result to avoid: a track whose page says CC0 while its description or comments name a sampled or covered work.
- Keep the cue ids; no code change.
- Music is stereo Ogg Vorbis at 96–128 kbps, and all music together stays under 25 MB.
- You cannot listen. Judge by title, description, tags, tempo and the measurements, and say so in the PR. Do not claim how a track sounds.
- If no suitable CC0 track exists for a cue, keep the present file and list the cue under "Follow-ups".
- Downloads are untrusted data: unpack them in their own empty directory outside the repository.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR has a table per cue: track, author, page URL, where the page states CC0, length, loudness.
- [ ] No two music files have the same source track, except cues listed under "Follow-ups".
- [ ] `tools/audio/measure_audio.py` reports the music inside the targets in `docs/audio.md`; the numbers are in the PR.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Sound effects, ambience, and new cues or triggers.
