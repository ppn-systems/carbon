// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.War;

namespace Carbon.Desktop.Rendering.World.Arenas;

/// <summary>
/// The three flags of a guild war arena (ADR-097): each in the ring that is the ground to hold, its cloth dropped and a new
/// one raised when the holder changes.
/// </summary>
public sealed class WarFlagPresenter
{
    /// <summary>Time the cloth takes to come down and the new one to go up.</summary>
    public const float ChangeSeconds = 0.5f;

    private const int Flags = 3;
    private const float RadiusTiles = Carbon.Combat.War.GuildWarRules.FlagRadiusTiles;

    private readonly GroundRingShape[] _rings = [new(), new(), new()];
    private readonly RingGlow[] _glow = new RingGlow[GroundRingShape.Segments];
    private readonly GuildWarFlagOwner[] _owners = new GuildWarFlagOwner[Flags];
    private readonly GuildWarFlagOwner[] _former = new GuildWarFlagOwner[Flags];
    private readonly float[] _changed = [ChangeSeconds, ChangeSeconds, ChangeSeconds];

    /// <summary>Gets the arena whose flags show, or -1.</summary>
    public int Arena { get; private set; } = -1;

    /// <summary>Initializes a presenter with no flag on the ground.</summary>
    public WarFlagPresenter() => Array.Fill(_glow, RingGlow.Calm);

    /// <summary>Takes this frame's holders of the arena's flags.</summary>
    public void Show(int arena, GuildWarFlagOwner centre, GuildWarFlagOwner north, GuildWarFlagOwner south)
    {
        if ((uint)arena >= WarfieldLayout.ArenaCount)
        {
            this.Clear();
            return;
        }

        bool fresh = arena != this.Arena;
        this.Arena = arena;
        this.Hold(0, centre, fresh);
        this.Hold(1, north, fresh);
        this.Hold(2, south, fresh);
    }

    /// <summary>Takes the flags off the ground.</summary>
    public void Clear() => this.Arena = -1;

    /// <summary>Moves the drop and raise of every changed cloth on by <paramref name="dt"/> seconds.</summary>
    internal void Step(float dt)
    {
        for (int flag = 0; flag < Flags; flag++)
        {
            _changed[flag] = MathF.Min(ChangeSeconds, _changed[flag] + MathF.Max(dt, 0f));
        }
    }

    /// <summary>Gets the holder whose cloth is drawn on a flag now, and how high it hangs.</summary>
    internal (GuildWarFlagOwner Owner, float Hoisted) ClothOf(int flag)
    {
        float t = Math.Clamp(_changed[flag] / ChangeSeconds, 0f, 1f);
        return t < 0.5f ? (_former[flag], 1f - (t * 2f)) : (_owners[flag], (t * 2f) - 1f);
    }

    /// <summary>Gets the cloth a flag shows: where nothing may slide, the new holder's is simply there.</summary>
    internal (GuildWarFlagOwner Owner, float Hoisted) ShownCloth(int flag, ImpactFeelOptions feel, bool plain) =>
        plain || feel.ReduceMotion ? (_owners[flag], 1f) : this.ClothOf(flag);

    /// <summary>Paints the flags and their rings in the ground pass.</summary>
    /// <param name="batch">World geometry.</param>
    /// <param name="tileSize">World units of one tile.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="wind">This frame's wind; each flag takes the gust of its own place.</param>
    /// <param name="feel">The player's motion choice.</param>
    /// <param name="plain">Low quality: the cloth hangs still.</param>
    internal void Draw(GeometryBatch batch, float tileSize, float time, float dt, in WindField wind, ImpactFeelOptions feel, bool plain)
    {
        if (this.Arena < 0)
        {
            return;
        }

        this.Step(dt);
        float px = PixelGround.Pixel(batch);
        for (int flag = 0; flag < Flags; flag++)
        {
            (int x, int y) = WarfieldLayout.GetFlagTile(this.Arena, flag);
            Vector2 at = new((x + 0.5f) * tileSize, (y + 0.5f) * tileSize);
            _rings[flag].Build(at, RadiusTiles * tileSize, px);
            GroundRingPainter.Draw(batch, _rings[flag], _glow, ColourOf(_owners[flag]), 0f, 0.9f);
            (GuildWarFlagOwner owner, float hoisted) = this.ShownCloth(flag, feel, plain);

            float blow = Math.Clamp(wind.Strength * (0.6f + wind.Gust(at)), 0f, 1f);
            WarFlagPainter.Draw(batch, at, owner, hoisted, plain ? 0f : time, plain ? 0f : blow);
        }
    }

    private static ColorRgba ColourOf(GuildWarFlagOwner owner) => owner switch
    {
        // Ours is the blue of the war's strip (GuildWarWidget).
        GuildWarFlagOwner.Own => GroundRingPainter.Tint(96, 165, 250),
        GuildWarFlagOwner.Enemy => GroundRingPainter.Tint(224, 104, 100),
        GuildWarFlagOwner.Neutral or _ => GroundRingPainter.Plain,
    };

    private void Hold(int flag, GuildWarFlagOwner owner, bool fresh)
    {
        if (fresh)
        {
            _owners[flag] = owner;
            _former[flag] = owner;
            _changed[flag] = ChangeSeconds;
            return;
        }

        if (_owners[flag] != owner)
        {
            _former[flag] = _owners[flag];
            _owners[flag] = owner;
            _changed[flag] = 0f;
        }
    }
}
