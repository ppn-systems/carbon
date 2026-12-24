// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// The living things of the ground in view. One sweep of the visible props and tiles hands every kind its places; each
/// then draws itself. Cosmetic only: nothing here is an entity or is sent anywhere.
/// </summary>
internal sealed class Wilds
{
    private const float WaterCell = 128f;

    private readonly GlowPlants _plants = new();
    private readonly MoonPools _pools = new();

    public FireflyField Fireflies { get; } = new();

    public ButterflyLife Butterflies { get; } = new();

    public FishLife Fish { get; } = new();

    public NightEyes Eyes { get; } = new();

    /// <summary>Gets the preset and clock of the last <see cref="DrawGround"/>.</summary>
    public WildsFrame Frame { get; private set; } = new(0f, Rich: true, Submerged: false, Vector2.Zero, Vector2.Zero, Vector2.Zero);

    /// <summary>Forgets every place (a cave, or another world).</summary>
    public void Clear()
    {
        this.Fireflies.Begin(Vector2.Zero);
        this.Butterflies.Clear();
        this.Fish.Clear();
        this.Eyes.Begin(0f);
    }

    /// <summary>Remembers the frame, finds the places in view and draws what lies on the ground.</summary>
    /// <param name="batch">The world batch.</param>
    /// <param name="world">The terrain and props.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="lights">The frame's lights.</param>
    /// <param name="frame">The frame.</param>
    /// <param name="poolIntensity">From <see cref="MoonPools.Intensity"/>.</param>
    /// <param name="steadyLights">Reduced flashes: glowing plants do not breathe.</param>
    /// <param name="still">Reduced motion: nothing darts, jumps or drifts.</param>
    public void DrawGround(
        GeometryBatch batch,
        ChunkWorld2D world,
        float tileSize,
        List<PointLight> lights,
        in WildsFrame frame,
        float poolIntensity,
        bool steadyLights,
        bool still)
    {
        this.Frame = frame;
        Vector2 min = frame.Min;
        Vector2 max = frame.Max;
        Vector2 centre = (min + max) * 0.5f;
        this.Fireflies.Begin(centre);
        _plants.Begin(centre);
        this.Eyes.Begin(frame.Time);

        this.SweepProps(batch, world, tileSize, in frame);
        this.SweepWater(world, tileSize, min, max);
        if (!frame.Rich)
        {
            this.Butterflies.Clear();
            this.Fish.Clear();
            return;
        }

        this.Butterflies.Survey(world, tileSize, min, max);
        this.Fish.Survey(world, tileSize, min, max);
        this.Fish.DrawShadows(batch, world, tileSize, frame.Time, frame.Player, still);
        _plants.SurveyFlowers(world, tileSize, min, max);
        _plants.Draw(batch, world, tileSize, lights, frame.Time, steadyLights);
        if (!frame.Submerged)
        {
            _pools.Collect(lights, still ? 0f : frame.Time, min, max, poolIntensity);
        }
    }

    private void SweepProps(GeometryBatch batch, ChunkWorld2D world, float tileSize, in WildsFrame frame)
    {
        const float Margin = 96f;
        foreach (Chunk2D chunk in world.ActiveChunks)
        {
            chunk.GetBounds(tileSize, out float cMinX, out float cMinY, out float cMaxX, out float cMaxY);
            if (cMaxX < frame.Min.X - Margin || cMinX > frame.Max.X + Margin || cMaxY < frame.Min.Y - Margin || cMinY > frame.Max.Y + Margin)
            {
                continue;
            }

            for (int i = 0; i < chunk.Props.Count; i++)
            {
                MapProp prop = chunk.Props[i];
                Vector2 at = prop.WorldPosition;
                if (at.X < frame.Min.X - Margin || at.X > frame.Max.X + Margin || at.Y < frame.Min.Y - Margin ||
                    at.Y > frame.Max.Y + Margin || prop.Destructibility.IsDestroyed)
                {
                    continue;
                }

                if (prop.Type is MapPropKind.Bush or MapPropKind.DryBush)
                {
                    uint seed = WildGrid.Seed(at, 0x425348u);
                    this.Eyes.Offer(at, seed, frame.Player);
                    this.Fireflies.Offer(at, seed);
                }
                else if (prop.Type == MapPropKind.MushroomCluster)
                {
                    _plants.OfferMushroom(at, prop.Radius);
                }
                else if (frame.Rich && prop.HasCanopy)
                {
                    CanopyShade.Draw(batch, in prop);
                }
            }
        }
    }

    // Fireflies also gather over the shallows.
    private void SweepWater(ChunkWorld2D world, float tileSize, Vector2 min, Vector2 max)
    {
        for (int cy = (int)System.MathF.Floor(min.Y / WaterCell); cy <= (int)System.MathF.Floor(max.Y / WaterCell); cy++)
        {
            for (int cx = (int)System.MathF.Floor(min.X / WaterCell); cx <= (int)System.MathF.Floor(max.X / WaterCell); cx++)
            {
                uint seed = WildGrid.Seed(cx, cy, 0x574154u);
                Vector2 at = WildGrid.Point(cx, cy, WaterCell, seed);
                if ((seed & 1u) == 0u && WildGrid.BiomeAt(world, tileSize, at) == BiomeKind.ShallowWater)
                {
                    this.Fireflies.Offer(at, seed);
                }
            }
        }
    }
}
