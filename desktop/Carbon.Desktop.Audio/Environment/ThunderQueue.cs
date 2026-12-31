// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Audio.Playback;

namespace Carbon.Desktop.Audio.Environment;

/// <summary>Thunder on its way: a landed strike is heard later the farther it fell. Allocation-free.</summary>
internal sealed class ThunderQueue
{
    /// <summary>Tiles sound travels in a second.</summary>
    public const float TilesPerSecond = 20f;

    /// <summary>Longest wait for a strike's thunder.</summary>
    public const float MaxDelaySeconds = 3f;

    /// <summary>A strike this near (tiles) cracks; a farther one rolls.</summary>
    public const float CrackTiles = 12f;

    private const int Capacity = 16;

    private readonly Clap[] _claps = new Clap[Capacity];
    private int _next;

    /// <summary>Plays what has arrived and takes up a strike that has just landed (ADR-091).</summary>
    public void Follow(GameAudio audio, in Surroundings now, in Surroundings before, Vector2 hero, float dt)
    {
        this.Update(audio, dt);
        if (now.LandedStrikes != before.LandedStrikes)
        {
            this.Add(now.StrikePosition, Vector2.Distance(now.StrikePosition, hero) / now.TileSize);
            this.Update(audio, 0f);
        }
    }

    /// <summary>Queues the thunder of a strike <paramref name="tiles"/> away.</summary>
    public void Add(Vector2 position, float tiles)
    {
        _claps[_next] = new Clap
        {
            Waiting = true,
            Position = position,
            Cue = WorldSoundCues.ThunderCue(tiles <= CrackTiles),
            Delay = MathF.Min(MaxDelaySeconds, tiles / TilesPerSecond),
        };
        _next = (_next + 1) % Capacity;
    }

    /// <summary>Plays the thunder that has arrived.</summary>
    public void Update(GameAudio audio, float dt)
    {
        for (int i = 0; i < _claps.Length; i++)
        {
            ref Clap clap = ref _claps[i];
            if (!clap.Waiting)
            {
                continue;
            }

            clap.Delay -= dt;
            if (clap.Delay <= 0f)
            {
                clap.Waiting = false;
                audio.PlayAt(clap.Cue, clap.Position);
            }
        }
    }

    /// <summary>Drops what is on its way (the world changed).</summary>
    public void Clear() => Array.Clear(_claps);

    private struct Clap
    {
        public bool Waiting;
        public Vector2 Position;
        public string Cue;
        public float Delay;
    }
}
