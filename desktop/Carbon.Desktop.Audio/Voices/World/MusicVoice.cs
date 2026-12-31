// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Audio.Playback;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Audio.Voices.World;

/// <summary>
/// Music and ambience in one (ADR-057): they follow the biome, the zone and the hour, a fight takes the music over, and
/// death silences it. Allocation-free.
/// </summary>
internal sealed class MusicVoice(GameAudio audio)
{
    /// <summary>Seconds combat music lingers after the last local strike or hit.</summary>
    public const float CombatLingerSeconds = 8f;

    private float _combatSeconds;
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
    public void Update(BiomeKind under, in Surroundings around, bool dead, bool bossFight, float dt)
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

        string music = audio.CombatMusic && bossFight ? AudioCueIds.MusicBoss
            : audio.CombatMusic && _combatSeconds > 0f ? AudioCueIds.MusicCombat
            : WorldSoundCues.ExplorationMusic(around.WorldKind, ArenaWorlds.Contains(around.WorldId), biome, around.Night);
        if (!string.Equals(music, this.Music, StringComparison.Ordinal))
        {
            this.Music = music;
            audio.PlayMusic(music, music == AudioCueIds.MusicBoss ? 1.2f : 3f);
        }
    }

    /// <summary>Starts the biome afresh and leaves the fight behind (the world changed).</summary>
    public void Forget()
    {
        _bed = default;
        _combatSeconds = 0f;
    }
}
