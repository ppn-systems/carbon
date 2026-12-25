// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// The dust a take-off or a landing raises, spray over water: square puffs on the art pixel grid from a fixed pool, the
/// oldest replaced when it is full. Nothing allocates.
/// </summary>
internal sealed class JumpDustVfx
{
    private const int MaxPuffs = 64;
    private const float CellUnits = 1.5f;

    private static readonly ColorRgba s_dustLight = new(200, 184, 148, 255);
    private static readonly ColorRgba s_dustShade = new(143, 127, 98, 255);
    private static readonly ColorRgba s_spray = new(191, 212, 230, 255);

    private readonly DustPuff[] _puffs = new DustPuff[MaxPuffs];
    private int _puffCount;
    private int _seedCursor = 1;

    /// <summary>Gets how many puffs are in the air.</summary>
    public int Count => _puffCount;

    /// <summary>Spawns a few small puffs under <paramref name="footPos"/> as a figure leaves the ground.</summary>
    public void SpawnTakeoff(Vector2 footPos, float actorRadius, bool isWater) => this.Spread(footPos, actorRadius, 5, 18f, 0.24f, 2, isWater);

    /// <summary>Spawns wider radial landing dust scaled by <paramref name="impactStrength"/>.</summary>
    public void SpawnLanding(Vector2 footPos, float actorRadius, float impactStrength, bool isWater)
    {
        float power = Math.Clamp(impactStrength, 0.45f, 1.3f);
        this.Spread(footPos, actorRadius, 9, 34f * power, 0.3f, power > 0.8f ? 3 : 2, isWater);
    }

    /// <summary>Advances the puffs by the frame's time.</summary>
    public void Update(float dt)
    {
        if (dt <= 0f)
        {
            return;
        }

        float drag = MathF.Exp(-6.2f * dt);
        for (int i = _puffCount - 1; i >= 0; i--)
        {
            ref DustPuff puff = ref _puffs[i];
            puff.Age += dt;
            if (puff.Age >= puff.Lifetime)
            {
                _puffs[i] = _puffs[--_puffCount];
                continue;
            }

            puff.Velocity *= drag;
            puff.Velocity.Y += 12f * dt;
            puff.Position += puff.Velocity * dt;
        }
    }

    /// <summary>Draws the puffs: each a square that loses a cell and half its strength late in its life.</summary>
    public void Draw(GeometryBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float pixel = WildPixels.Of(batch);
        for (int i = 0; i < _puffCount; i++)
        {
            ref readonly DustPuff puff = ref _puffs[i];
            bool late = puff.Age > puff.Lifetime * 0.55f;
            int cells = late && puff.Cells > 1 ? puff.Cells - 1 : puff.Cells;
            float size = WildPixels.Length(cells * CellUnits, pixel);
            WildPixels.Box(batch, puff.Position, size, size, puff.Color.WithAlpha(late ? (byte)130 : (byte)220), pixel);
        }
    }

    private void Spread(Vector2 footPos, float actorRadius, int count, float speed, float lifetime, int cells, bool isWater)
    {
        float radius = MathF.Max(6f, actorRadius);
        for (int i = 0; i < count; i++)
        {
            float jitter = this.NextSignedUnit();
            float angle = (i / (float)count * MathF.Tau) + (jitter * 0.3f);
            Vector2 way = new(MathF.Cos(angle), MathF.Sin(angle) * 0.42f);
            ColorRgba color = isWater ? s_spray : ((i & 1) == 0 ? s_dustLight : s_dustShade);
            this.Add(new DustPuff
            {
                Position = footPos + (way * (radius * 0.6f)),
                Velocity = (way * (speed + (MathF.Abs(jitter) * 18f)) * (radius / 8f)) + new Vector2(0f, -7f - (MathF.Abs(jitter) * 6f)),
                Lifetime = lifetime + (MathF.Abs(jitter) * 0.1f),
                Cells = (i % 3) == 0 ? cells : Math.Max(1, cells - 1),
                Color = color,
            });
        }
    }

    private void Add(in DustPuff puff)
    {
        if (_puffCount < MaxPuffs)
        {
            _puffs[_puffCount++] = puff;
            return;
        }

        int oldest = 0;
        for (int i = 1; i < MaxPuffs; i++)
        {
            if (_puffs[i].Age > _puffs[oldest].Age)
            {
                oldest = i;
            }
        }

        _puffs[oldest] = puff;
    }

    private float NextSignedUnit()
    {
        unchecked
        {
            _seedCursor = (_seedCursor * 1664525) + 1013904223;
            uint bits = ((uint)_seedCursor >> 16) & 0xFFFFu;
            return (bits / 32767.5f) - 1f;
        }
    }

    private struct DustPuff
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Age;
        public float Lifetime;
        public int Cells;
        public ColorRgba Color;
    }
}
