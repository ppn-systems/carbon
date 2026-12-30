// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Atmospherics.Weather;

/// <summary>
/// The living things of the ground in view. One sweep of the visible props and tiles hands every kind its places; each
/// then draws itself. Cosmetic only: nothing here is an entity or is sent anywhere.
/// </summary>
internal sealed class Wilds
{
    private const float WaterCell = 128f;

    // The eyes come out only when the night is this deep.
    private const float EyesNight = 0.6f;

    private readonly GlowPlants _plants = new();
    private readonly MoonPools _pools = new();
    private readonly FireflyField _fireflies = new();
    private readonly ButterflyLife _butterflies = new();
    private readonly FishLife _fish = new();
    private readonly NightEyes _eyes = new();

    // Where the player stood when the places were last found.
    private Vector2 _player;
    private bool _submerged;

    /// <summary>Forgets every place (a cave, or another world).</summary>
    public void Clear()
    {
        _fireflies.Clear();
        _plants.Clear();
        _pools.Clear();
        _butterflies.Clear();
        _fish.Clear();
        _eyes.Clear();
    }

    /// <summary>Finds the places in view and draws what lies on the ground.</summary>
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
        _player = frame.Player;
        _submerged = frame.Submerged;
        Vector2 min = frame.Min;
        Vector2 max = frame.Max;
        Vector2 centre = (min + max) * 0.5f;
        _fireflies.Begin(centre);
        _plants.Begin(centre);
        _eyes.Begin(frame.Time);

        this.SweepProps(batch, world, tileSize, in frame);
        this.SweepWater(world, tileSize, min, max);
        _eyes.Settle();
        if (!frame.Rich)
        {
            _butterflies.Clear();
            _fish.Clear();
            return;
        }

        _butterflies.Survey(world, tileSize, min, max);
        _fish.Survey(world, tileSize, min, max);
        _fish.DrawShadows(batch, world, tileSize, frame.Time, frame.Player, still);
        _plants.SurveyFlowers(world, tileSize, min, max);
        _plants.Draw(batch, world, tileSize, lights, frame.Time, steadyLights);
        if (!frame.Submerged)
        {
            _pools.Collect(lights, still ? 0f : frame.Time, min, max, poolIntensity, world);
        }
    }

    /// <summary>Draws what moves over the ground of the last <see cref="DrawGround"/>. Low shows the fireflies only.</summary>
    /// <param name="batch">The world batch.</param>
    /// <param name="sky">The frame.</param>
    public void DrawAbove(GeometryBatch batch, in SkyFrame sky)
    {
        float time = sky.Time;
        if (sky.Rich)
        {
            if (!sky.ReduceMotion)
            {
                _fish.DrawJump(batch, time);
            }

            _butterflies.Draw(batch, time, _player, AmbientLife.DayActivity(sky.Night, sky.Rain), sky.ReduceMotion);
            if (sky.NightDepth > EyesNight)
            {
                _eyes.Draw(batch, time);
            }
        }

        // Fireflies are of the air: a diver sees none.
        float fade = _submerged ? 0f : FireflyField.Fade(sky.Night, sky.Rain);
        if (fade > 0f)
        {
            _fireflies.Draw(batch, time, fade, sky.BloodMoon, sky.Rich, sky.ReduceFlashes);
        }
    }

    /// <summary>
    /// Adds the lit fireflies and the watching eyes as small lights, at the places <see cref="DrawAbove"/> draws them.
    /// Low draws them without light.
    /// </summary>
    public void CollectLights(List<PointLight> lights, in SkyFrame sky)
    {
        if (!sky.Rich)
        {
            return;
        }

        float fade = _submerged ? 0f : FireflyField.Fade(sky.Night, sky.Rain);
        if (fade > 0f)
        {
            _fireflies.CollectLights(lights, sky.Time, fade, sky.BloodMoon, sky.ReduceFlashes);
        }

        if (sky.NightDepth > EyesNight)
        {
            _eyes.CollectLights(lights, sky.Time);
        }
    }

    private void SweepProps(GeometryBatch batch, ChunkWorld2D world, float tileSize, in WildsFrame frame)
    {
        const float Margin = 64f;
        foreach (Chunk2D chunk in world.Chunks.Active)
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
                    _eyes.Offer(at, seed, frame.Player);
                    _fireflies.Offer(at, seed);
                }
                else if (prop.Type == MapPropKind.MushroomCluster)
                {
                    _plants.OfferMushroom(at, prop.Radius);
                }
                else if (prop.HasCanopy && CanopyShade.Touches(in prop, frame.Min, frame.Max))
                {
                    CanopyShade.Draw(batch, in prop, frame.Rich);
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
                    _fireflies.Offer(at, seed);
                }
            }
        }
    }
}
