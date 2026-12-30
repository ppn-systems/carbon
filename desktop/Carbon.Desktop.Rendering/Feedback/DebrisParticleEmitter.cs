// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.VectorArt.Animation.Poses;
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

    private const float FadeStepSeconds = 0.075f;

    private static readonly ColorRgba s_spark = new(254, 240, 138, 255);
    private static readonly ColorRgba s_ink = new(20, 24, 36, 255);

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

    /// <summary>Drops every particle.</summary>
    public void Forget()
    {
        Array.Clear(_particles);
        _nextParticleCursor = 0;
    }

    /// <summary>Gets how many live particles have this colour (tests).</summary>
    internal int CountLive(ColorRgba color)
    {
        int count = 0;
        for (int i = 0; i < MaxDebrisParticles; i++)
        {
            if (_particles[i].RemainingLife > 0f && _particles[i].Color.Equals(color))
            {
                count++;
            }
        }

        return count;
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

            if (p.Delay > 0f)
            {
                p.Delay -= frameDt;
                continue;
            }

            p.RemainingLife -= frameDt;
            p.Position += p.Velocity * frameDt;
            if (!p.Grounded)
            {
                p.Velocity = new Vector2(p.Velocity.X * (1f - Math.Clamp(frameDt * 3.5f, 0f, 0.5f)), p.Velocity.Y + (190f * frameDt));
                continue;
            }

            // A chip flies over its ground line: down, one bounce, and there it lies.
            p.Height += p.Rise * frameDt;
            p.Rise -= p.Gravity * frameDt;
            if (p.Height <= 0f && p.Rise < 0f)
            {
                p.Height = 0f;
                if (p.Bounce > 0f)
                {
                    p.Rise = -p.Rise * p.Bounce;
                    p.Bounce = 0f;
                }
                else
                {
                    p.Rise = 0f;
                    p.Velocity = Vector2.Zero;
                }
            }
        }
    }

    /// <inheritdoc/>
    public void SpawnStrikeBurst(Vector2 position, Vector2 direction, ImpactMaterial material, float intensity, bool reducedFlashes = false)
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
            (float bodySize, float glintSize, int glintEvery, float life) = material switch
            {
                ImpactMaterial.Wood => (2.2f, 2.2f, 3, 0.42f),
                ImpactMaterial.Stone => (2.4f, 1.4f, 3, 0.36f),
                ImpactMaterial.Bone => (2.2f, 1.6f, 3, 0.40f),
                ImpactMaterial.Slime => (3.0f, 2.0f, 3, 0.44f),
                ImpactMaterial.Spectral => (2.4f, 1.8f, 3, 0.50f),
                ImpactMaterial.Ember => (1.8f, 1.6f, 2, 0.46f),
                ImpactMaterial.Chitin => (2.4f, 1.8f, 3, 0.36f),
                ImpactMaterial.Flesh or _ => (1.8f, 3.2f, 4, 0.34f),
            };

            // Reduced flashes leaves the glints out of every material but flesh, whose pale puff is no flash.
            bool glint = i % glintEvery == 0 && (!reducedFlashes || material == ImpactMaterial.Flesh);
            ColorRgba color = glint ? ImpactMaterialColors.Glint(material) : ImpactMaterialColors.Body(material);
            float size = glint ? glintSize : bodySize;
            this.Add(new DebrisParticle(position, vel, color, size, life + (i % 3 * 0.05f)) { MaxLife = life + 0.1f });
        }
    }

    /// <summary>Throws the chips of a blow on a prop, in the prop's own colours; they fall to its foot, bounce once and lie.</summary>
    public void SpawnImpactDebris(in PropImpactEvent impact, float animTime, PropChipColors colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        int count = impact.IsDestroyed ? 14 : impact.WasTierBlocked ? 8 : 10;
        uint seed = SeedOf(impact.TileX, impact.TileY, animTime);
        for (int i = 0; i < count; i++)
        {
            int pick = i % 5 == 4 ? 2 : i % 2;
            ColorRgba colour = impact.WasTierBlocked ? s_spark
                : impact.Category == PropCategory.Structure ? PropChipColors.OfStructure(impact.Material, pick)
                : colors.Of(impact.PropType, pick);
            float way = (Next(ref seed) * 2f) - 1f;
            this.Add(new DebrisParticle(
                impact.WorldPosition + new Vector2(way * 5f, (Next(ref seed) - 0.5f) * 5f),
                new Vector2(way * (30f + (Next(ref seed) * 40f)), 0f),
                colour,
                size: 2.6f,
                life: 0.7f)
            {
                Grounded = true,
                Height = 5f + (Next(ref seed) * 8f),
                Rise = 40f + (Next(ref seed) * 60f),
                Gravity = 520f,
                Bounce = 0.35f,
            });
        }
    }

    /// <summary>
    /// Throws the rubble of a rock that has just broken: outlined chunks that hop, bounce once and lie, and a little dust.
    /// Nothing shows until <paramref name="delay"/> has passed.
    /// </summary>
    public void SpawnRubble(MapPropKind kind, Vector2 foot, float delay, PropChipColors colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        uint seed = SeedOf((int)foot.X, (int)foot.Y, 0f);
        int count = 5 + (int)(seed % 3U);
        for (int i = 0; i < count; i++)
        {
            float way = ((i + (Next(ref seed) * 0.6f)) / count * 2f) - 1f;
            float hop = 8f + (Next(ref seed) * 4f);

            // Up and down again within a quarter second, a bounce of three units, then still.
            const float Gravity = 1400f;
            this.Add(new DebrisParticle(foot + new Vector2(way * 6f, (Next(ref seed) - 0.5f) * 8f), new Vector2(way * 52f, 0f), colors.Of(kind, i % 3), size: 4.5f, life: 0.76f)
            {
                Grounded = true,
                Outlined = true,
                Delay = delay,
                Rise = MathF.Sqrt(2f * Gravity * hop),
                Gravity = Gravity,
                Bounce = 0.5f,
            });
        }

        this.SpawnDust(foot, 8, delay, seed);
    }

    /// <summary>Throws <paramref name="count"/> cells of the dust of the ground.</summary>
    public void SpawnDust(Vector2 foot, int count, float delay, uint seed) =>
        this.SpawnCells(foot, count, JumpDustVfx.DustLight, JumpDustVfx.DustShade, delay, seed);

    /// <summary>Throws <paramref name="count"/> small cells of two colours up from a point, to fall and lie by it.</summary>
    public void SpawnCells(Vector2 foot, int count, ColorRgba light, ColorRgba shade, float delay, uint seed, float height = 0f)
    {
        for (int i = 0; i < count; i++)
        {
            float way = (Next(ref seed) * 2f) - 1f;
            // From up in a crown it drifts down; from the ground it is thrown up.
            bool drifting = height > 0f;
            this.Add(new DebrisParticle(foot + new Vector2(way * 8f, (Next(ref seed) - 0.5f) * 6f), new Vector2(way * (drifting ? 14f : 46f), 0f), i % 3 == 0 ? shade : light, size: 3f, life: drifting ? 0.8f : 0.55f)
            {
                Grounded = true,
                Delay = delay,
                Height = height + 2f + (Next(ref seed) * 6f),
                Rise = drifting ? 8f : 30f + (Next(ref seed) * 45f),
                Gravity = drifting ? 110f : 260f,
            });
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

            this.Add(new DebrisParticle(broke.WorldPosition + new Vector2(0f, -10f), vel, color, size: i % 4 == 0 ? 2.2f : 3.4f, life: 0.6f + (i % 5 * 0.08f))
            {
                MaxLife = 0.92f,
            });
        }
    }

    public void Draw(GeometryBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float pixel = WildPixels.Of(batch);
        for (int i = 0; i < MaxDebrisParticles; i++)
        {
            ref readonly DebrisParticle p = ref _particles[i];
            if (p.RemainingLife <= 0f || p.Delay > 0f)
            {
                continue;
            }

            if (p.Grounded)
            {
                // Solid while it flies and lies, then gone in two steps.
                byte step = p.RemainingLife > 2f * FadeStepSeconds ? (byte)255 : p.RemainingLife > FadeStepSeconds ? (byte)170 : (byte)85;
                Vector2 at = p.Position - new Vector2(0f, p.Height);
                float side = WildPixels.Length(p.Size, pixel);
                if (p.Outlined)
                {
                    WildPixels.Box(batch, at, side + (pixel * 2f), side + (pixel * 2f), s_ink.WithAlpha(step), pixel);
                }

                WildPixels.Box(batch, at, side, side, p.Color.WithAlpha(step), pixel);
                continue;
            }

            // Whole art pixels that fade in three steps.
            float left = p.RemainingLife / p.MaxLife;
            byte alpha = left > 2f / 3f ? (byte)255 : left > 1f / 3f ? (byte)170 : (byte)85;
            float cells = WildPixels.Length(p.Size, pixel);
            WildPixels.Box(batch, p.Position, cells, cells, p.Color.WithAlpha(alpha), pixel);
        }
    }

    private static uint SeedOf(int x, int y, float time) => (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(time * 1000f);

    // A number in [0, 1) off the running seed.
    private static float Next(ref uint seed)
    {
        seed = (seed * 1664525U) + 1013904223U;
        return (seed >> 16) / 65536f;
    }

    private void Add(in DebrisParticle particle)
    {
        _particles[_nextParticleCursor] = particle;
        _nextParticleCursor = (_nextParticleCursor + 1) % MaxDebrisParticles;
    }

    private struct DebrisParticle(Vector2 position, Vector2 velocity, ColorRgba color, float size, float life)
    {
        public Vector2 Position = position;
        public Vector2 Velocity = velocity;
        public readonly ColorRgba Color = color;
        public readonly float Size = size;
        public float RemainingLife = life;
        public float MaxLife = life;
        public float Delay;
        public float Height;
        public float Rise;
        public float Gravity;
        public float Bounce;
        public bool Grounded;
        public bool Outlined;
    }
}
