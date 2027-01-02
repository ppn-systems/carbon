// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Audio.Environment;
using Carbon.App.Audio.Playback;
using Carbon.Maps.Biomes;

namespace Carbon.App.Audio.Voices.World;

/// <summary>
/// Music and ambience in one (ADR-057): they follow the biome, the zone and the hour, a fight takes the music over, and
/// death silences it. Allocation-free.
/// </summary>
internal sealed class MusicVoice(GameAudio audio)
{
    /// <summary>Seconds combat music lingers after the last local strike or hit.</summary>
    public const float CombatLingerSeconds = 8f;

    // Above the first the music is worn thin, above the second there is none; each comes back a step lower.
    private const float ThinFrom = 0.35f;
    private const float GoneFrom = 0.7f;
    private const float Back = 0.1f;

    private float _combatSeconds;
    private int _worn;
    private BiomeBed _bed;

    /// <summary>Gets the music cue last asked for.</summary>
    public string? Music { get; private set; }

    /// <summary>Gets the ambience cue last asked for.</summary>
    public string? Ambience { get; private set; }

    /// <summary>Lets the time pass in which a fight still sounds.</summary>
    public void Advance(float dt) => _combatSeconds = MathF.Max(0f, _combatSeconds - dt);

    /// <summary>Notes that the hero struck or was struck.</summary>
    public void Fought() => _combatSeconds = CombatLingerSeconds;

    /// <summary>Plays the hero's death and stops the music, at the frame they die.</summary>
    public void Mourn(bool dead, bool wasDead)
    {
        if (dead && !wasDead)
        {
            audio.Play(AudioCueIds.PlayerDeath);
            audio.Play(AudioCueIds.DeathSting);
            audio.PlayMusic(null, 1f);
            this.Music = null;
        }
    }

    /// <summary>Asks for the ambience and the music of where the hero is now.</summary>
    public void Update(BiomeKind under, in Surroundings around, bool dead, bool bossFight, float dt, DreadView dread = default)
    {
        BiomeKind biome = _bed.Follow(under, dt);
        string ambience = WorldSoundCues.AmbienceCue(biome, around.Night);
        if (!string.Equals(ambience, this.Ambience, StringComparison.Ordinal))
        {
            this.Ambience = ambience;
            audio.PlayAmbience(ambience);
        }

        if (dead)
        {
            return;
        }

        this.Wear(dread.Below ? dread.Level : 0f);
        string? music = audio.CombatMusic && bossFight ? AudioCueIds.MusicBoss
            : audio.CombatMusic && _combatSeconds > 0f ? AudioCueIds.MusicCombat
            : _worn == 2 ? null
            : _worn == 1 ? AudioCueIds.MusicUnderworldThin
            : WorldSoundCues.ExplorationMusic(around.WorldKind, ArenaWorlds.Contains(around.WorldId), biome, around.Night);
        if (!string.Equals(music, this.Music, StringComparison.Ordinal))
        {
            this.Music = music;
            audio.PlayMusic(music, music == AudioCueIds.MusicBoss ? 1.2f : _worn > 0 ? 6f : 3f);
        }
    }

    private void Wear(float level)
    {
        int reached = level >= GoneFrom ? 2 : level >= ThinFrom ? 1 : 0;
        int held = level >= GoneFrom - Back ? 2 : level >= ThinFrom - Back ? 1 : 0;
        _worn = Math.Max(reached, Math.Min(_worn, held));
    }

    /// <summary>Starts the biome afresh and leaves the fight behind (the world changed).</summary>
    public void Forget()
    {
        _bed = default;
        _combatSeconds = 0f;
        _worn = 0;
    }
}
