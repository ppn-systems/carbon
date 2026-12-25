// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Where the drops land: three cells that jump off the ground, or a broken ring that widens on water. A roof catches the
/// rain, and each place is a hash of its index and its turn, so nothing is stored. Allocation-free.
/// </summary>
internal static class RainSplashes
{
    /// <summary>The places of a full downpour.</summary>
    public const int Places = 60;

    /// <summary>How long one place takes before the next drop lands elsewhere.</summary>
    public const float TurnSeconds = 0.45f;

    /// <summary>How long a splash on land lasts.</summary>
    public const float LandSeconds = 0.2f;

    private const double HomeSpread = 4096d;

    private static readonly ColorRgba s_land = new(0xD6, 0xE8, 0xF8, 230);
    private static readonly ColorRgba s_ring = new(0xB4, 0xD0, 0xEA, 220);

    /// <summary>Gets where place <paramref name="i"/> is now and how old its drop is, in seconds.</summary>
    public static (Vector2 At, float Age) PlaceOf(int i, float time, in RectangleF window)
    {
        float turns = (time / TurnSeconds) + AmbientAnimator.Hash01(81u, i);
        int turn = (int)turns;
        uint seed = 83u + ((uint)turn * 2654435761u);
        Vector2 at = ViewWrap.Into(AmbientAnimator.Hash01(seed, i) * HomeSpread, AmbientAnimator.Hash01(seed, i + Places) * HomeSpread, in window);
        return (at, (turns - turn) * TurnSeconds);
    }

    /// <summary>Draws the splashes in a view.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="chunkWorld">The world, for its roofs and water.</param>
    /// <param name="view">The view in world units.</param>
    /// <param name="amount">How hard it rains, 0..1.</param>
    /// <param name="time">Animation time in seconds.</param>
    public static void Draw(GeometryBatch batch, ChunkWorld2D chunkWorld, in RectangleF view, float amount, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(chunkWorld);
        int count = (int)MathF.Round(Places * Math.Clamp(amount, 0f, 1f));
        float cell = WildPixels.Of(batch);
        float tileSize = chunkWorld.TileSize;
        for (int i = 0; i < count; i++)
        {
            (Vector2 at, float age) = PlaceOf(i, time, in view);
            int tx = (int)MathF.Floor(at.X / tileSize);
            int ty = (int)MathF.Floor(at.Y / tileSize);
            if (chunkWorld.Buildings.IsRoofedAt(tx, ty))
            {
                continue;
            }

            Vector2 origin = WildPixels.Snap(at, cell);
            if (WaterWading.IsWater(chunkWorld.PeekTileAtWorld(tx, ty).Biome) && !chunkWorld.IsBridgeAtWorld(tx, ty))
            {
                DrawRing(batch, origin, age / TurnSeconds, cell);
            }
            else if (age < LandSeconds)
            {
                DrawDrop(batch, origin, age / LandSeconds, cell);
            }
        }
    }

    /// <summary>Draws a splash on land at <paramref name="age"/> of its life (0..1): the drop jumps two cells and is gone.</summary>
    public static void DrawDrop(GeometryBatch batch, Vector2 origin, float age, float cell)
    {
        ArgumentNullException.ThrowIfNull(batch);
        int high = (int)MathF.Round(2f * MathF.Sin(MathF.PI * Math.Clamp((age * 0.75f) + 0.15f, 0f, 1f)));
        int spread = 1 + (int)MathF.Round(age);
        ColorRgba color = s_land.WithAlphaFactor(1f - (age * age * 0.8f));
        WildPixels.Block(batch, origin, 0, -high, 1, 1, color, cell);
        WildPixels.Block(batch, origin, -spread, -(high / 2), 1, 1, color, cell);
        WildPixels.Block(batch, origin, spread, -(high / 2), 1, 1, color, cell);
    }

    /// <summary>Draws a ring on water at <paramref name="age"/> of its life (0..1): four runs that widen from 4 to 12 units.</summary>
    public static void DrawRing(GeometryBatch batch, Vector2 origin, float age, float cell)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float width = 4f + (8f * age);
        int half = Math.Max(1, (int)MathF.Round(width * 0.5f / cell));
        int high = Math.Max(1, (int)MathF.Round(width * 0.25f / cell));
        int run = Math.Max(1, half);
        ColorRgba color = s_ring.WithAlphaFactor(1f - (age * age));
        WildPixels.Block(batch, origin, -(run / 2), -high, run, 1, color, cell);
        WildPixels.Block(batch, origin, -(run / 2), high, run, 1, color, cell);
        WildPixels.Block(batch, origin, -half - 1, 0, 1, 1, color, cell);
        WildPixels.Block(batch, origin, half + 1, 0, 1, 1, color, cell);
    }
}
