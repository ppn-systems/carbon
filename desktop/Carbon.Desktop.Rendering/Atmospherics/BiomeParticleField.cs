// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Draws the <see cref="BiomeParticles"/> of the biome under the camera, cross-fading with <see cref="BiomeCrossFade"/> when
/// it changes. The state is that fade and the integrated wind phase.
/// </summary>
internal sealed class BiomeParticleField
{
    private const float StreakHalfWidth = 0.3f;
    private const float MinLayerWeight = 0.02f;

    // Each biome owns a fixed slot range, so a biome's particles keep their positions while they cross-fade.
    // A biome's budget never exceeds MaxParticlesPerFrame (140), so a stride of 200 keeps the ranges apart.
    private const int BiomeSlotStride = 200;
    private const float LightRadius = 28f;
    private const float LightIntensity = 0.6f;

    private float _windPhase;

    /// <summary>Gets the biome under the camera and how far it has faded in.</summary>
    public BiomeCrossFade Fade { get; } = new();

    /// <summary>Advances the cross-fade, the wind phase and the sampling clock by one frame.</summary>
    /// <param name="dt">Real frame time in seconds.</param>
    /// <param name="wind">The wind strength this frame (<see cref="WindField.Strength"/>).</param>
    /// <returns><see langword="true"/> when the renderer should sample the biome under the camera now.</returns>
    public bool Advance(float dt, float wind)
    {
        _windPhase += dt * wind;
        return this.Fade.Advance(dt);
    }

    /// <summary>
    /// Splits the particle budget between the current and previous biome by blend. The two counts always sum to the
    /// budget (or the current count alone when there is no previous biome), so the total never exceeds it.
    /// </summary>
    /// <param name="budget">The quality's budget.</param>
    /// <param name="blend">The cross-fade progress (0 = all previous, 1 = all current).</param>
    /// <param name="hasPrevious">Whether a different previous biome is still fading out.</param>
    /// <returns>The particle counts for the current and previous biome.</returns>
    public static (int Current, int Previous) SplitBudget(int budget, float blend, bool hasPrevious)
    {
        if (!hasPrevious)
        {
            return (budget, 0);
        }

        int current = Math.Clamp((int)MathF.Round(budget * blend), 0, budget);
        return (current, budget - current);
    }

    /// <summary>
    /// Draws the particles of the current and previous biome, sharing the quality's budget between them by blend.
    /// Glowing kinds add point lights only on High quality at night, at most <see cref="BiomeParticles.MaxLights"/>.
    /// </summary>
    /// <param name="batch">The world geometry batch.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="viewMin">View top-left in world pixels.</param>
    /// <param name="viewMax">View bottom-right in world pixels.</param>
    /// <param name="quality">The graphics preset (its budget caps the particle count).</param>
    /// <param name="nightFactor">How dark it is: 0 at noon, 1 at midnight.</param>
    /// <param name="lights">The frame's light list; glowing kinds append to it.</param>
    /// <param name="opacityScale">Outdoor visibility multiplier (<c>1</c> outdoors, fading to <c>0</c> indoors).</param>
    /// <param name="buildings">Optional building grid used to skip particles over roofed tiles.</param>
    /// <param name="tileSize">World tile edge in pixels when <paramref name="buildings"/> is provided.</param>
    /// <param name="houses">Optional houses in view for O(1) lock-free roofed tile checks.</param>
    /// <param name="rain">Rain intensity: falling snow takes the place of a biome's own flakes.</param>
    public void Draw(
        GeometryBatch batch,
        float time,
        Vector2 viewMin,
        Vector2 viewMax,
        GraphicsQuality quality,
        float nightFactor,
        List<PointLight> lights,
        float opacityScale = 1f,
        BuildingGrid? buildings = null,
        float tileSize = 0f,
        HousesInView? houses = null,
        float rain = 0f)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(lights);
        if (!this.Fade.HasBiome || opacityScale < MinLayerWeight)
        {
            return;
        }

        int budget = Math.Min(BiomeParticles.BudgetFor(quality), BiomeParticles.MaxParticlesPerFrame);
        if (budget <= 0)
        {
            return;
        }

        BiomeKind current = this.Fade.Current;
        BiomeKind previous = this.Fade.Previous;
        float blend = this.Fade.Blend;
        bool fading = previous != current;
        (int currentCount, int previousCount) = SplitBudget(budget, blend, fading);
        bool emitLights = quality == GraphicsQuality.High && nightFactor > 0.5f;
        int lightsAdded = 0;
        this.DrawLayer(batch, current, currentCount, blend * opacityScale, rain, time, viewMin, viewMax, emitLights, lights, ref lightsAdded, buildings, tileSize, houses);
        if (fading)
        {
            this.DrawLayer(batch, previous, previousCount, (1f - blend) * opacityScale, rain, time, viewMin, viewMax, emitLights, lights, ref lightsAdded, buildings, tileSize, houses);
        }
    }

    internal static bool IsParticleHidden(float opacityScale, BuildingGrid? buildings, Vector2 position, float tileSize) =>
        IsParticleHidden(opacityScale, buildings, position, tileSize, houses: null);

    internal static bool IsParticleHidden(float opacityScale, BuildingGrid? buildings, Vector2 position, float tileSize, HousesInView? houses)
    {
        if (opacityScale < MinLayerWeight)
        {
            return true;
        }

        if (tileSize > 0f)
        {
            int tx = (int)MathF.Floor(position.X / tileSize);
            int ty = (int)MathF.Floor(position.Y / tileSize);
            if (houses is not null)
            {
                if (houses.IsRoofedTile(tx, ty))
                {
                    return true;
                }
            }
            else if (buildings is not null && buildings.IsRoofedAt(tx, ty))
            {
                return true;
            }
        }

        return false;
    }

    private void DrawLayer(
        GeometryBatch batch,
        BiomeKind biome,
        int count,
        float weight,
        float rain,
        float time,
        Vector2 viewMin,
        Vector2 viewMax,
        bool emitLights,
        List<PointLight> lights,
        ref int lightsAdded,
        BuildingGrid? buildings,
        float tileSize,
        HousesInView? houses)
    {
        ReadOnlySpan<AmbientParticleKind> kinds = BiomeParticles.KindsFor(biome);
        if (kinds.Length == 0 || weight < MinLayerWeight)
        {
            return;
        }

        // Slots depend only on the biome, so a fading biome's particles keep their positions and simply fade out.
        int slotBase = (int)biome * BiomeSlotStride;
        count = (int)(count * BiomeParticles.ShareFor(biome));
        for (int i = 0; i < count; i++)
        {
            AmbientParticleKind kind = kinds[i % kinds.Length];
            int slot = slotBase + i;
            if (!BiomeParticles.TrySample(kind, slot, time, viewMin, viewMax, this._windPhase, out Vector2 position, out float size, out ColorRgba color))
            {
                continue;
            }

            // Snow that falls from the sky takes the place of the flakes the biome sheds by itself.
            float shown = kind == AmbientParticleKind.Snow ? weight * Math.Clamp(1f - (rain * 3f), 0f, 1f) : weight;
            if (IsParticleHidden(shown, buildings, position, tileSize, houses))
            {
                continue;
            }

            byte alpha = (byte)Math.Clamp(color.A * shown, 0f, 255f);
            ColorRgba faded = color with { A = alpha };
            DrawParticle(batch, kind, position, size, faded, time, slot);

            if (emitLights && lightsAdded < BiomeParticles.MaxLights && (kind == AmbientParticleKind.Embers || kind == AmbientParticleKind.Spores))
            {
                lights.Add(new PointLight(position, LightRadius, new ColorRgba(color.R, color.G, color.B), LightIntensity * weight));
                lightsAdded++;
            }
        }
    }

    private static void DrawParticle(GeometryBatch batch, AmbientParticleKind kind, Vector2 p, float size, ColorRgba color, float time, int slot)
    {
        if (kind == AmbientParticleKind.Sand)
        {
            DrawStreak(batch, p, size, color);
        }
        else if (kind is AmbientParticleKind.Petals or AmbientParticleKind.Leaves)
        {
            DrawPetal(batch, p, size, color, (time * 2.2f) + slot);
        }
        else
        {
            DrawMote(batch, p, size, color);
        }
    }

    // A round particle is a square of whole art cells: nothing on the ground is a smooth circle.
    private static void DrawMote(GeometryBatch batch, Vector2 p, float size, ColorRgba color)
    {
        float cell = WildPixels.Of(batch);
        WildPixels.Box(batch, p, size * 1.5f, size * 1.5f, color, cell);
    }

    /// <summary>A thin streak blown along the wind.</summary>
    private static void DrawStreak(GeometryBatch batch, Vector2 p, float size, ColorRgba color)
    {
        (Vector2 along, Vector2 across) = StreakAxes(size);
        batch.FillTriangle(p - along, p + across, p + along, color);
        batch.FillTriangle(p - along, p + along, p - across, color);
    }

    /// <summary>
    /// Gets a sand streak's half-length and half-width vectors: long along the wind, a fraction of the size across. The
    /// width used to be the whole length turned a quarter, which drew every streak as a tile-sized diamond.
    /// </summary>
    internal static (Vector2 Along, Vector2 Across) StreakAxes(float size)
    {
        Vector2 along = new(size * 2.5f, size * 0.3f);
        Vector2 across = Vector2.Normalize(new Vector2(-along.Y, along.X)) * (size * StreakHalfWidth);
        return (along, across);
    }

    /// <summary>A petal seen tumbling, like the falling leaves.</summary>
    private static void DrawPetal(GeometryBatch batch, Vector2 p, float size, ColorRgba color, float angle)
    {
        Vector2 along = new(MathF.Cos(angle) * size, MathF.Sin(angle) * size * 0.5f);
        Vector2 across = new(-along.Y * 0.55f, along.X * 0.55f);
        batch.FillTriangle(p - along, p + across, p + along, color);
        batch.FillTriangle(p - along, p + along, p - across, color);
    }
}
