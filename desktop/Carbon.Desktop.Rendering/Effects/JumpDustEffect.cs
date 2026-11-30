// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// Pre-allocated particle and expanding ground-ring pool for takeoff and landing dust/splash bursts (zero allocation).
/// </summary>
internal sealed class JumpDustEffect
{
    private const int MaxPuffs = 64;
    private const int MaxRings = 16;

    private struct DustPuff
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Radius;
        public float Age;
        public float Lifetime;
        public ColorRgba Color;
    }

    private struct DustRing
    {
        public Vector2 Center;
        public float StartRadius;
        public float EndRadius;
        public float Age;
        public float Lifetime;
        public float Stroke;
        public ColorRgba Color;
    }

    private readonly DustPuff[] _puffs = new DustPuff[MaxPuffs];
    private readonly DustRing[] _rings = new DustRing[MaxRings];
    private int _puffCount;
    private int _ringCount;
    private int _seedCursor = 1;

    /// <summary>Spawns subtle ground puffs and a crisp takeoff ripple under <paramref name="footPos"/>.</summary>
    public void SpawnTakeoff(Vector2 footPos, float actorRadius, bool isWater)
    {
        float baseRadius = MathF.Max(6f, actorRadius);
        ColorRgba puffColor = isWater ? new ColorRgba(214, 242, 255, 195) : new ColorRgba(226, 214, 186, 175);
        ColorRgba ringColor = isWater ? new ColorRgba(186, 230, 253, 165) : new ColorRgba(236, 224, 198, 130);

        this.AddRing(footPos, baseRadius * 0.45f, baseRadius * 1.45f, 0.24f, 1.3f, ringColor);

        const int count = 5;
        for (int i = 0; i < count; i++)
        {
            float jitter = this.NextSignedUnit();
            float angle = (i / (float)count * MathF.Tau) + (jitter * 0.35f);
            float speed = (18f + (MathF.Abs(jitter) * 14f)) * (baseRadius / 8f);
            Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle) * 0.42f);
            this.AddPuff(
                footPos + (dir * (baseRadius * 0.35f)),
                (dir * speed) + new Vector2(0f, -6f - (MathF.Abs(jitter) * 5f)),
                (1.9f + (MathF.Abs(jitter) * 1.1f)) * (baseRadius / 8f),
                0.24f + (MathF.Abs(jitter) * 0.08f),
                puffColor);
        }
    }

    /// <summary>Spawns wider radial landing dust and cushion ripple scaled by <paramref name="impactStrength"/>.</summary>
    public void SpawnLanding(Vector2 footPos, float actorRadius, float impactStrength, bool isWater)
    {
        float baseRadius = MathF.Max(6f, actorRadius);
        float power = Math.Clamp(impactStrength, 0.45f, 1.3f);
        ColorRgba puffColor = isWater ? new ColorRgba(224, 245, 255, 210) : new ColorRgba(224, 210, 178, 195);
        ColorRgba ringColor = isWater ? new ColorRgba(186, 230, 253, 185) : new ColorRgba(235, 221, 188, 150);

        this.AddRing(footPos, baseRadius * 0.55f, baseRadius * (1.75f + (0.45f * power)), 0.30f, 1.55f, ringColor);

        const int count = 7;
        for (int i = 0; i < count; i++)
        {
            float jitter = this.NextSignedUnit();
            float angle = (i / (float)count * MathF.Tau) + (jitter * 0.28f);
            float speed = (24f + (MathF.Abs(jitter) * 18f)) * power * (baseRadius / 8f);
            Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle) * 0.40f);
            this.AddPuff(
                footPos + (dir * (baseRadius * 0.42f)),
                (dir * speed) + new Vector2(0f, -7f - (MathF.Abs(jitter) * 6f)),
                (2.2f + (MathF.Abs(jitter) * 1.3f)) * (0.75f + (0.25f * power)) * (baseRadius / 8f),
                0.28f + (MathF.Abs(jitter) * 0.10f),
                puffColor);
        }
    }

    /// <summary>Advances active dust puffs and rings cleanly with frame delta.</summary>
    public void Update(float dt)
    {
        if (dt <= 0f)
        {
            return;
        }

        for (int i = _puffCount - 1; i >= 0; i--)
        {
            ref DustPuff p = ref _puffs[i];
            p.Age += dt;
            if (p.Age >= p.Lifetime)
            {
                _puffs[i] = _puffs[--_puffCount];
                continue;
            }

            float drag = MathF.Exp(-6.2f * dt);
            p.Velocity *= drag;
            p.Velocity.Y += 12f * dt;
            p.Position += p.Velocity * dt;
        }

        for (int i = _ringCount - 1; i >= 0; i--)
        {
            ref DustRing r = ref _rings[i];
            r.Age += dt;
            if (r.Age >= r.Lifetime)
            {
                _rings[i] = _rings[--_ringCount];
            }
        }
    }

    /// <summary>Draws expanding ground ripples and dust puffs onto <paramref name="batch"/>.</summary>
    public void Draw(GeometryBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);

        for (int i = 0; i < _ringCount; i++)
        {
            ref readonly DustRing r = ref _rings[i];
            float t = Math.Clamp(r.Age / r.Lifetime, 0f, 1f);
            float easeOut = 1f - ((1f - t) * (1f - t));
            float radius = r.StartRadius + ((r.EndRadius - r.StartRadius) * easeOut);
            byte alpha = (byte)(r.Color.A * (1f - t) * (1f - t));
            if (alpha > 2)
            {
                batch.DrawCircle(r.Center, radius, new ColorRgba(r.Color.R, r.Color.G, r.Color.B, alpha), 16, r.Stroke * (1f - (0.35f * t)));
            }
        }

        for (int i = 0; i < _puffCount; i++)
        {
            ref readonly DustPuff p = ref _puffs[i];
            float t = Math.Clamp(p.Age / p.Lifetime, 0f, 1f);
            float scale = 0.72f + (0.65f * t);
            byte alpha = (byte)(p.Color.A * (1f - t) * (1f - (0.35f * t)));
            if (alpha > 2)
            {
                batch.FillCircle(p.Position, p.Radius * scale, new ColorRgba(p.Color.R, p.Color.G, p.Color.B, alpha), 10);
            }
        }
    }

    private void AddPuff(Vector2 pos, Vector2 vel, float radius, float lifetime, ColorRgba color)
    {
        if (_puffCount >= MaxPuffs)
        {
            _puffs[0] = new DustPuff { Position = pos, Velocity = vel, Radius = radius, Age = 0f, Lifetime = lifetime, Color = color };
            return;
        }

        _puffs[_puffCount++] = new DustPuff
        {
            Position = pos,
            Velocity = vel,
            Radius = radius,
            Age = 0f,
            Lifetime = lifetime,
            Color = color,
        };
    }

    private void AddRing(Vector2 center, float startRadius, float endRadius, float lifetime, float stroke, ColorRgba color)
    {
        if (_ringCount >= MaxRings)
        {
            _rings[0] = new DustRing { Center = center, StartRadius = startRadius, EndRadius = endRadius, Age = 0f, Lifetime = lifetime, Stroke = stroke, Color = color };
            return;
        }

        _rings[_ringCount++] = new DustRing
        {
            Center = center,
            StartRadius = startRadius,
            EndRadius = endRadius,
            Age = 0f,
            Lifetime = lifetime,
            Stroke = stroke,
            Color = color,
        };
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
}
