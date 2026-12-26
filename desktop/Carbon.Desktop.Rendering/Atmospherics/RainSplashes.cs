// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Where the drops land: three cells that jump off the ground, or a broken ring that widens on water. A roof catches the
/// rain. A place is chosen in the view when its turn starts and holds there for the turn. Allocation-free.
/// </summary>
internal sealed class RainSplashes
{
    /// <summary>The places of a full downpour.</summary>
    public const int Places = 60;

    /// <summary>How long one place takes before the next drop lands elsewhere.</summary>
    public const float TurnSeconds = 0.45f;

    /// <summary>How long a splash on land lasts.</summary>
    public const float LandSeconds = 0.2f;

    private static readonly ColorRgba s_land = new(0xD6, 0xE8, 0xF8, 230);
    private static readonly ColorRgba s_ring = new(0xB4, 0xD0, 0xEA, 220);

    private readonly Vector2[] _places = new Vector2[Places];

    // The turn each place was chosen for; no turn is negative, so zero marks a place never chosen.
    private readonly int[] _chosen = new int[Places];

    // The tiles whose roofs the world has already been asked about, and for which buildings.
    private (ChunkWorld2D? World, int Revision, int Left, int Top, int Right, int Bottom) _asked;

    /// <summary>Gets where place <paramref name="i"/> is now and how old its drop is, in seconds.</summary>
    public (Vector2 At, float Age) PlaceOf(int i, float time, in RectangleF window)
    {
        float turns = (time / TurnSeconds) + AmbientAnimator.Hash01(81u, i);
        int turn = (int)turns;
        if (_chosen[i] != turn + 1)
        {
            uint seed = 83u + ((uint)turn * 2654435761u);
            _chosen[i] = turn + 1;
            _places[i] = new Vector2(
                window.X + (AmbientAnimator.Hash01(seed, i) * window.Width),
                window.Y + (AmbientAnimator.Hash01(seed, i + Places) * window.Height));
        }

        return (_places[i], (turns - turn) * TurnSeconds);
    }

    /// <summary>Draws the splashes in a view.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="chunkWorld">The world, for its roofs and water.</param>
    /// <param name="view">The view in world units.</param>
    /// <param name="amount">How hard it rains, 0..1.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="puddles">The puddles, in which a drop makes a ring of its own.</param>
    public void Draw(GeometryBatch batch, ChunkWorld2D chunkWorld, in RectangleF view, float amount, float time, PuddleLayer? puddles = null)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(chunkWorld);
        int count = (int)MathF.Round(Places * Math.Clamp(amount, 0f, 1f));
        float cell = WildPixels.Of(batch);
        float tileSize = chunkWorld.TileSize;
        if (count > 0)
        {
            this.AskRoofs(chunkWorld, in view);
        }

        for (int i = 0; i < count; i++)
        {
            (Vector2 at, float age) = this.PlaceOf(i, time, in view);
            int tx = (int)MathF.Floor(at.X / tileSize);
            int ty = (int)MathF.Floor(at.Y / tileSize);
            if (chunkWorld.Buildings.Roofs.IsRoofedAt(tx, ty))
            {
                continue;
            }

            Vector2 origin = WildPixels.Snap(at, cell);
            if (WaterWading.IsWater(chunkWorld.PeekTileAtWorld(tx, ty).Biome) && !chunkWorld.IsBridgeAtWorld(tx, ty))
            {
                DrawRing(batch, origin, age / TurnSeconds, cell);
            }
            else if (puddles is not null && puddles.TryFind(at, out PuddleSpot spot, out PuddleShape water))
            {
                DrawPuddleRing(batch, in spot, water, at, age / TurnSeconds);
            }
            else if (age < LandSeconds)
            {
                DrawDrop(batch, origin, age / LandSeconds, cell);
            }
        }
    }

    // The world remembers each answer and allocates to do so. A drop lands on a new tile every turn, so all the tiles in
    // view are asked at once when the view or the buildings change, and a still view allocates nothing afterwards.
    private void AskRoofs(ChunkWorld2D chunkWorld, in RectangleF view)
    {
        float tileSize = chunkWorld.TileSize;
        (ChunkWorld2D, int, int, int, int, int) now = (
            chunkWorld,
            chunkWorld.Buildings.Revision,
            (int)MathF.Floor(view.X / tileSize),
            (int)MathF.Floor(view.Y / tileSize),
            (int)MathF.Floor((view.X + view.Width) / tileSize),
            (int)MathF.Floor((view.Y + view.Height) / tileSize));
        if (now == _asked)
        {
            return;
        }

        _asked = now;
        for (int ty = _asked.Top; ty <= _asked.Bottom; ty++)
        {
            for (int tx = _asked.Left; tx <= _asked.Right; tx++)
            {
                _ = chunkWorld.Buildings.Roofs.IsRoofedAt(tx, ty);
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

    /// <summary>
    /// Draws a ring in a puddle at <paramref name="age"/> of its life (0..1): it widens to 5 cells and is cut where the
    /// water ends.
    /// </summary>
    public static void DrawPuddleRing(GeometryBatch batch, in PuddleSpot spot, PuddleShape water, Vector2 at, float age)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(water);
        int column = (int)MathF.Floor((at.X - spot.Corner.X) / PuddleSpot.Cell);
        int row = (int)MathF.Floor((at.Y - spot.Corner.Y) / PuddleSpot.Cell);
        int half = age < 0.34f ? 0 : age < 0.67f ? 1 : 2;
        ColorRgba color = s_ring.WithAlphaFactor(1f - (age * age * 0.85f));
        if (half == 0)
        {
            RingCell(batch, in spot, water, column, row, color);
            return;
        }

        for (int x = -half + 1; x < half; x++)
        {
            RingCell(batch, in spot, water, column + x, row - 1, color);
            RingCell(batch, in spot, water, column + x, row + 1, color);
        }

        RingCell(batch, in spot, water, column - half, row, color);
        RingCell(batch, in spot, water, column + half, row, color);
    }

    private static void RingCell(
        GeometryBatch batch, in PuddleSpot spot, PuddleShape water, int column, int row, ColorRgba color)
    {
        if (water.Holds(column, row))
        {
            Vector2 corner = spot.Corner + (new Vector2(column, row) * PuddleSpot.Cell);
            batch.FillRectangle(new RectangleF(corner.X, corner.Y, PuddleSpot.Cell, PuddleSpot.Cell), color);
        }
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
