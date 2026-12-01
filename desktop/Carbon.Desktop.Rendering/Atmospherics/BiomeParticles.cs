// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>The kinds of ambient particle a biome sheds over the view.</summary>
public enum AmbientParticleKind : byte
{
    /// <summary>No particles.</summary>
    None = 0,

    /// <summary>White snowflakes, slow fall and wind drift.</summary>
    Snow = 1,

    /// <summary>Grey ash falling.</summary>
    Ash = 2,

    /// <summary>Orange embers rising; they glow at night.</summary>
    Embers = 3,

    /// <summary>Green-yellow spores wandering slowly; they glow faintly at night.</summary>
    Spores = 4,

    /// <summary>Pink petals tumbling down, like leaves.</summary>
    Petals = 5,

    /// <summary>Sand streaks blown sideways by the wind.</summary>
    Sand = 6,
}

/// <summary>
/// Per-biome ambient particles (docs/art/graphics-quality.md). Each particle is a pure function of its kind, its slot
/// and time, so nothing is stored or allocated per frame. Cosmetic only: nothing gameplay-relevant reads it.
/// </summary>
internal static class BiomeParticles
{
    /// <summary>The most particles drawn in one frame (the High budget). Never exceeded.</summary>
    public const int MaxParticlesPerFrame = 140;

    /// <summary>The most point lights the glowing kinds add in one frame.</summary>
    public const int MaxLights = 8;

    private const int MediumBudget = 60;
    private const int HighBudget = MaxParticlesPerFrame;

    private static readonly AmbientParticleKind[] s_snow = [AmbientParticleKind.Snow];
    private static readonly AmbientParticleKind[] s_ashAndEmbers = [AmbientParticleKind.Ash, AmbientParticleKind.Embers];
    private static readonly AmbientParticleKind[] s_spores = [AmbientParticleKind.Spores];
    private static readonly AmbientParticleKind[] s_petals = [AmbientParticleKind.Petals];
    private static readonly AmbientParticleKind[] s_sand = [AmbientParticleKind.Sand];
    private static readonly AmbientParticleKind[] s_none = [];

    /// <summary>Gets the particle kinds a biome sheds (empty for biomes without ambient particles).</summary>
    /// <param name="biome">The biome.</param>
    /// <returns>The kinds, in the order they share the biome's budget.</returns>
    public static ReadOnlySpan<AmbientParticleKind> KindsFor(BiomeType biome)
    {
        if (biome is BiomeType.FrozenTundra or BiomeType.AlpinePeaks)
        {
            return s_snow;
        }

        if (biome == BiomeType.VolcanicAshland)
        {
            return s_ashAndEmbers;
        }

        if (biome is BiomeType.MistySwamp or BiomeType.TropicalJungle)
        {
            return s_spores;
        }

        if (biome == BiomeType.BlossomWoods)
        {
            return s_petals;
        }

        if (biome == BiomeType.DuneDesert)
        {
            return s_sand;
        }

        return s_none;
    }

    /// <summary>Gets how many particles a graphics preset draws per frame.</summary>
    /// <param name="quality">The preset.</param>
    /// <returns>0 on Low, 60 on Medium, 140 on High.</returns>
    public static int BudgetFor(GraphicsQuality quality) => quality switch
    {
        GraphicsQuality.High => HighBudget,
        GraphicsQuality.Medium => MediumBudget,
        GraphicsQuality.Low or _ => 0,
    };

    /// <summary>Gets one particle of <paramref name="kind"/> at <paramref name="time"/>, wrapped inside the view.</summary>
    /// <param name="kind">The particle kind.</param>
    /// <param name="slot">The particle slot within its layer.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="viewMin">View top-left in world pixels.</param>
    /// <param name="viewMax">View bottom-right in world pixels.</param>
    /// <param name="wind">Wind strength (<see cref="WindField.Strength"/>), 0..about 2.</param>
    /// <param name="position">The particle's world position, inside the view.</param>
    /// <param name="size">The particle's radius (or half-length for sand), in world pixels.</param>
    /// <param name="color">The particle's colour, before any cross-fade.</param>
    /// <returns><see langword="true"/> when the kind draws a particle; <see langword="false"/> for <see cref="AmbientParticleKind.None"/>.</returns>
    public static bool TrySample(
        AmbientParticleKind kind,
        int slot,
        float time,
        Vector2 viewMin,
        Vector2 viewMax,
        float wind,
        out Vector2 position,
        out float size,
        out ColorRgba color)
    {
        position = viewMin;
        size = 0f;
        color = default;
        if (kind == AmbientParticleKind.None)
        {
            return false;
        }

        uint seed = ((uint)kind * 7919u) ^ ((uint)slot * 104729u);
        float baseX = AmbientAnimator.Hash01(seed, 1);
        float baseY = AmbientAnimator.Hash01(seed, 2);
        float phase = AmbientAnimator.Hash01(seed, 3) * MathF.Tau;
        float jitter = AmbientAnimator.Hash01(seed, 4);

        // Positions are in normalised view space; each kind moves along its own path, then wraps into 0..1.
        float x;
        float y;
        switch (kind)
        {
            case AmbientParticleKind.Snow:
                x = baseX + (time * 0.012f * wind) + (MathF.Sin((time * 0.9f) + phase) * 0.01f);
                y = baseY + (time * 0.045f);
                size = 1.4f + (jitter * 1.8f);
                color = new ColorRgba(245, 248, 255, 230);
                break;
            case AmbientParticleKind.Ash:
                x = baseX + (time * 0.02f * wind) + (MathF.Sin((time * 0.6f) + phase) * 0.008f);
                y = baseY + (time * 0.06f);
                size = 1.0f + (jitter * 1.4f);
                color = new ColorRgba(128, 124, 120, 200);
                break;
            case AmbientParticleKind.Embers:
                x = baseX + (MathF.Sin((time * 1.3f) + phase) * 0.02f) + (time * 0.008f * wind);
                y = baseY - (time * 0.07f);
                size = 1.2f + (jitter * 1.2f);
                color = new ColorRgba(255, 150, 50, 240);
                break;
            case AmbientParticleKind.Spores:
                x = baseX + (MathF.Sin((time * 0.35f) + phase) * 0.04f);
                y = baseY + (MathF.Cos((time * 0.27f) + phase) * 0.03f) - (time * 0.005f);
                size = 1.6f + (jitter * 1.4f);
                color = new ColorRgba(200, 230, 90, 210);
                break;
            case AmbientParticleKind.Petals:
                x = baseX + (time * 0.025f * wind) + (MathF.Sin((time * 1.1f) + phase) * 0.02f);
                y = baseY + (time * 0.035f);
                size = 2.6f + (jitter * 1.6f);
                color = new ColorRgba(244, 165, 196, 230);
                break;
            case AmbientParticleKind.Sand:
                x = baseX + (time * 0.22f * wind);
                y = baseY;
                size = 2.5f + (jitter * 2.5f);
                color = new ColorRgba(214, 186, 120, 160);
                break;
            case AmbientParticleKind.None:
            default:
                return false;
        }

        Vector2 span = viewMax - viewMin;
        position = viewMin + new Vector2(Wrap01(x) * span.X, Wrap01(y) * span.Y);
        return true;
    }

    /// <summary>Wraps a value into [0, 1), keeping the result strictly below 1 so it never leaves the view.</summary>
    private static float Wrap01(float value)
    {
        float wrapped = value - MathF.Floor(value);
        return MathF.Min(wrapped, 0.99999f);
    }
}
