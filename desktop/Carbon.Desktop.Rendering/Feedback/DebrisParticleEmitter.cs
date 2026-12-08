// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// Allocation-free ring-buffered particle emitter and integrator for impact splinters, stone chips, and shattered item
/// shards (ADR-035, SRP).
/// </summary>
internal sealed class DebrisParticleEmitter : IImpactParticleSink
{
    private const int MaxDebrisParticles = 256;

    /// <summary>Shards a broken item throws before its enhancement bonus (ADR-035).</summary>
    internal const int ItemBreakShardCount = 26;

    private readonly DebrisParticle[] _particles = new DebrisParticle[MaxDebrisParticles];
    private int _nextParticleCursor;

    /// <summary>Gets how many debris and shatter particles are alive (tests and diagnostics).</summary>
    internal int LiveParticleCount
    {
        get
        {
            int live = 0;
            for (int i = 0; i < MaxDebrisParticles; i++)
            {
                if (_particles[i].RemainingLife > 0f)
                {
                    live++;
                }
            }

            return live;
        }
    }

    public void Update(float frameDt)
    {
        for (int i = 0; i < MaxDebrisParticles; i++)
        {
            ref DebrisParticle p = ref _particles[i];
            if (p.RemainingLife <= 0f)
            {
                continue;
            }

            p.RemainingLife -= frameDt;
            p.Position += p.Velocity * frameDt;
            p.Velocity = new Vector2(p.Velocity.X * (1f - Math.Clamp(frameDt * 3.5f, 0f, 0.5f)), p.Velocity.Y + (190f * frameDt));
        }
    }

    /// <inheritdoc/>
    public void SpawnStrikeBurst(Vector2 position, Vector2 direction, ImpactMaterial material, float intensity)
    {
        Vector2 dir = direction.LengthSquared() > 1e-4f ? Vector2.Normalize(direction) : Vector2.UnitX;
        float baseAngle = MathF.Atan2(dir.Y, dir.X);
        int count = (int)MathF.Round((material == ImpactMaterial.Flesh ? 9f : 8f) * Math.Clamp(intensity, 0.5f, 2f));
        uint seed = (uint)(position.X * 92821f) ^ (uint)(position.Y * 68917f) ^ ((uint)material * 2654435761U);
        for (int i = 0; i < count; i++)
        {
            seed = (seed * 1664525U) + 1013904223U;
            float spread = (((seed & 0xFFFF) / 65535f) - 0.5f) * 1.6f;
            float speed = 60f + (((seed >> 16) & 0xFF) / 255f * 70f);
            float angle = baseAngle + spread;
            Vector2 vel = new(MathF.Cos(angle) * speed, (MathF.Sin(angle) * speed * 0.6f) - 40f);
            (ColorRgba color, float size, float life) = material switch
            {
                ImpactMaterial.Wood => (i % 3 == 0 ? new ColorRgba(253, 230, 138, 255) : new ColorRgba(180, 120, 66, 255), 2.2f, 0.42f),
                ImpactMaterial.Stone => (i % 3 == 0 ? new ColorRgba(254, 243, 199, 255) : new ColorRgba(120, 128, 140, 255), i % 3 == 0 ? 1.4f : 2.4f, 0.36f),
                ImpactMaterial.Flesh or _ => (i % 4 == 0 ? new ColorRgba(255, 241, 242, 255) : new ColorRgba(225, 29, 72, 255), i % 4 == 0 ? 3.2f : 1.8f, 0.34f),
            };
            _particles[_nextParticleCursor] = new DebrisParticle(position, vel, color, size, life + (i % 3 * 0.05f), life + 0.1f);
            _nextParticleCursor = (_nextParticleCursor + 1) % MaxDebrisParticles;
        }
    }

    public void SpawnImpactDebris(in PropImpactEvent impact, float animTime)
    {
        int count = impact.IsDestroyed ? 22 : impact.WasTierBlocked ? 10 : 12;
        uint seed = (uint)(impact.TileX * 73856093) ^ (uint)(impact.TileY * 19349663) ^ (uint)(animTime * 1000f);

        for (int i = 0; i < count; i++)
        {
            seed = (seed * 1664525U) + 1013904223U;
            float angle = (seed & 0xFFFF) / 65535f * MathF.Tau;
            float speed = (impact.IsDestroyed ? 55f : 38f) + (((seed >> 16) & 0xFF) / 255f * 65f);
            Vector2 vel = new(MathF.Cos(angle) * speed, (MathF.Sin(angle) * speed * 0.55f) - 55f);

            ColorRgba color = impact.WasTierBlocked
                ? new ColorRgba(254, 240, 138, 255)
                : impact.Category == PropCategory.Mineral
                    ? impact.PropType is MapPropKind.CrystalCluster or MapPropKind.GlacialCrystal
                        ? new ColorRgba(56, 189, 248, 255)
                        : (i % 3 == 0 ? new ColorRgba(245, 158, 11, 255) : new ColorRgba(148, 163, 184, 255))
                    : (i % 3 == 0 ? new ColorRgba(74, 222, 128, 255) : new ColorRgba(210, 168, 114, 255));

            _particles[_nextParticleCursor] = new DebrisParticle(
                impact.WorldPosition + new Vector2(0f, -4f),
                vel,
                color,
                size: impact.IsDestroyed ? 3.2f : 2.5f,
                remainingLife: 0.48f + (i % 4 * 0.08f),
                maxLife: 0.72f);
            _nextParticleCursor = (_nextParticleCursor + 1) % MaxDebrisParticles;
        }
    }

    public void SpawnItemBreakShatter(in ItemBreakEvent broke, float animTime)
    {
        int count = ItemBreakShardCount + Math.Min((int)broke.UpgradeLevel, 10);
        uint seed = (broke.ItemId * 2654435761U) ^ (uint)(animTime * 1000f);
        for (int i = 0; i < count; i++)
        {
            seed = (seed * 1664525U) + 1013904223U;
            float angle = (seed & 0xFFFF) / 65535f * MathF.Tau;
            float speed = 70f + (((seed >> 16) & 0xFF) / 255f * 80f);
            Vector2 vel = new(MathF.Cos(angle) * speed, (MathF.Sin(angle) * speed * 0.6f) - 85f);
            ColorRgba color = (i % 4) switch
            {
                0 => new ColorRgba(255, 236, 179, 255),
                1 => new ColorRgba(148, 163, 184, 255),
                2 => new ColorRgba(203, 213, 225, 255),
                _ => new ColorRgba(180, 132, 84, 255),
            };

            _particles[_nextParticleCursor] = new DebrisParticle(
                broke.WorldPosition + new Vector2(0f, -10f),
                vel,
                color,
                size: i % 4 == 0 ? 2.2f : 3.4f,
                remainingLife: 0.6f + (i % 5 * 0.08f),
                maxLife: 0.92f);
            _nextParticleCursor = (_nextParticleCursor + 1) % MaxDebrisParticles;
        }
    }

    public void Draw(GeometryBatch batch)
    {
        for (int i = 0; i < MaxDebrisParticles; i++)
        {
            ref readonly DebrisParticle p = ref _particles[i];
            if (p.RemainingLife <= 0f)
            {
                continue;
            }

            byte alpha = (byte)(Math.Clamp(p.RemainingLife / p.MaxLife, 0f, 1f) * 255f);
            ColorRgba color = new(p.Color.R, p.Color.G, p.Color.B, alpha);
            batch.FillRectangle(new RectangleF(p.Position.X - (p.Size * 0.5f), p.Position.Y - (p.Size * 0.5f), p.Size, p.Size), color);
        }
    }

    private struct DebrisParticle(
        Vector2 position,
        Vector2 velocity,
        ColorRgba color,
        float size,
        float remainingLife,
        float maxLife)
    {
        public Vector2 Position = position;
        public Vector2 Velocity = velocity;
        public readonly ColorRgba Color = color;
        public readonly float Size = size;
        public float RemainingLife = remainingLife;
        public readonly float MaxLife = maxLife;
    }
}
