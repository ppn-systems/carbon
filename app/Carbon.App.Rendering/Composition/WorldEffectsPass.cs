// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Atmospherics.Biomes;
using Carbon.App.Rendering.Atmospherics.Particles;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.Composition.Passes;
using Carbon.App.Rendering.Effects;
using Carbon.App.Rendering.Effects.Moments;
using Carbon.App.Rendering.Effects.Skills;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Rendering.World;
using Carbon.App.Rendering.World.Actors;
using Carbon.App.Rendering.World.Flight;
using Carbon.App.Rendering.World.Flight.Balloon;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.Rendering.World.Shots;
using Carbon.App.Rendering.World.Sky;
using Carbon.App.Rendering.World.Structures;
using Carbon.App.Rendering.World.Structures.Lighting;
using Carbon.App.Rendering.World.Terrain.Roofs;
using Carbon.App.Rendering.World.Underground;
using Carbon.App.Rendering.World.Weathering;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;

namespace Carbon.App.Rendering.Composition;

/// <summary>
/// Draws the moments at a player's feet, and what hangs over the figures and canopies: the cave portals and balloons, the sky foreground of a
/// town, the particles of the biome, debris, swing ribbons and the fishing line (SRP).
/// </summary>
internal sealed class WorldEffectsPass(CombatFeedbackTracker feedback, TownSky townSky, HeroSight sight, LoadedArt art)
{
    private readonly VisibleStructureEffectIndex _structureEffects = new(
        StructureKind.CaveEntrance, StructureKind.CaveExit, StructureKind.AirshipBalloon,
        StructureKind.HotSpring, StructureKind.DeepShaft, StructureKind.DeepAscent);
    private readonly BiomeParticleField _biomeParticles = new();
    private readonly AirshipBalloonRenderer _balloons = new();
    private readonly BalloonCampRenderer _camps = new();

    private readonly MomentEffects _moments = new();
    private readonly ShotStage _shots = new();

    /// <summary>Forgets the biome and the moments of the world left behind.</summary>
    public void Reset()
    {
        _biomeParticles.Fade.Forget();
        _moments.Breakthroughs.Reset();
        _shots.Forget();
    }

    /// <summary>Draws what a moment paints on the ground, before the figures, and adds its light.</summary>
    public void DrawGround(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights, in FigureViews views, in HeroViews own)
    {
        this.Feel(in frame);
        _moments.DrawGround(batch, views.Terrain, own.Combat, frame.Plain, lights, frame.Dt);
        _ = _structureEffects.Refresh(frame.Chunks);
        if (frame.Chunks.Generator is UnderworldWorldGenerator)
        {
            LavaSurface.Draw(
                batch, lights, frame.Chunks, frame.View, frame.Time, frame.Plain || frame.Feel.ReduceMotion,
                frame.Sky.Gloom > 0.02f);
        }

        MineMouths.Draw(batch, frame.Chunks, _structureEffects.GetSpan(StructureKind.CaveEntrance), art.Library, frame.View);
        _camps.Draw(
            batch, _structureEffects.GetSpan(StructureKind.AirshipBalloon), lights, frame.Chunks, frame.View, frame.Time, frame.Sky.Night,
            frame.Feel.ReduceMotion || frame.Plain);
        if (EffectLights.Allowed(frame.Plain, frame.Feel.ReduceFlashes))
        {
            CastLights.Collect(lights, views.Terrain, own.Combat);
            FireworkLights.Collect(lights, views.Season);
        }
    }

    public void Draw(
        in WorldFrame frame, GeometryBatch batch, List<PointLight> lights, HousesInView? houses, in FigureViews views, in HeroViews own, ITravelSession travel)
    {
        this.Feel(in frame);
        float tileSize = frame.TileSize;
        _ = _structureEffects.Refresh(frame.Chunks);
        bool collectLights = frame.Sky.Gloom > 0.02f;

        if (views.Terrain.WorldKind == Contracts.Common.Worlds.WorldKind.TownHub)
        {
            townSky.DrawAbove(batch, frame.Chunks, lights, travel.Shrines);
        }

        // Ambient particles of the biome under the camera (BiomeParticles): none in town hubs or while submerged.
        this.DrawBiomeParticles(in frame, batch, lights, houses, views.Terrain);

        _moments.DrawAir(batch);
        _shots.Advance(views.Terrain, frame.View, frame.Dt);
        _shots.Draw(batch, lights, new ShotSettings(frame.Plain, frame.Feel.ReduceFlashes, frame.Feel.ReduceMotion));
        feedback.DrawDebrisParticles(batch);
        feedback.DrawLeaves(batch, views.Terrain);
        WorldActorRenderer.DrawActionTrails(batch, views.Terrain, own.Combat, frame.Hero, frame.Feel.ReduceMotion, frame.Feel.ReduceFlashes);
        MineMouths.Collect(lights, frame.Chunks, _structureEffects.GetSpan(StructureKind.CaveEntrance), frame.View, collectLights);
        CaveExitDaylight.Draw(
            batch, lights, _structureEffects.GetSpan(StructureKind.CaveExit), tileSize, frame.View,
            views.Terrain.Sky.TimeHour ?? 12f, frame.Time, frame.Feel.ReduceMotion, collectLights);
        DeepWayLights.Draw(
            batch, lights, _structureEffects.GetSpan(StructureKind.DeepShaft), _structureEffects.GetSpan(StructureKind.DeepAscent),
            tileSize, frame.View, frame.Time, frame.Feel.ReduceMotion, collectLights);
        BalloonSky air = new(
            frame.Time, frame.Sky.Night, frame.Feel.ReduceMotion || frame.Plain, frame.Feel.ReduceFlashes, frame.Wind);
        _balloons.Draw(batch, _structureEffects.GetSpan(StructureKind.AirshipBalloon), lights, tileSize, frame.View, in air, sight, art.Journeys.Flaring);
        this.DrawSteam(in frame, batch);
        foreach (PointLight glow in art.Journeys.Glows)
        {
            lights.Add(glow);
        }
    }

    // Over the figures: Low and Reduce Motion keep a still pool.
    private void DrawSteam(in WorldFrame frame, GeometryBatch batch)
    {
        if (frame.Plain || frame.Feel.ReduceMotion)
        {
            return;
        }

        float tileSize = frame.TileSize;
        foreach ((int tx, int ty) in _structureEffects.GetSpan(StructureKind.HotSpring))
        {
            Vector2 corner = new(tx * tileSize, ty * tileSize);
            if (frame.Chunks.Records.TryGetRecord(tx, ty, out StructureRecord record) && record.AnchorOffsetX == 0 && record.AnchorOffsetY == 0)
            {
                float seed = AmbientAnimator.Hash01(1847u, (tx * 7919) + ty);
                SpringPainter.DrawSteam(batch, corner, tileSize / 32f, frame.Time, seed, frame.Wind);
            }
        }
    }

    // Cast effects hold their shape and only fade with Reduce Motion.
    private void Feel(in WorldFrame frame)
    {
        _moments.ReduceMotion = frame.Feel.ReduceMotion;
        _moments.ReduceFlashes = frame.Feel.ReduceFlashes;
    }

    // Drips in a cave, dust and wisps in a crypt, dust in the torch light of a tower.
    private void DrawAirUnder(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights)
    {
        Vector2 hero = frame.Hero / frame.TileSize;
        UndergroundSpot spot = UndergroundPlaces.At(frame.Chunks.Generator, (int)MathF.Floor(hero.X), (int)MathF.Floor(hero.Y));
        ParticleScene scene = new(
            frame.Time, frame.View.Rect, frame.Quality, 0f, 0f, 1f, frame.Feel.ReduceMotion, frame.Sky.ReduceFlashes, frame.Wind, frame.LeafWind);
        _biomeParticles.DrawUnder(batch, in scene, spot, lights);
    }

    private void DrawBiomeParticles(
        in WorldFrame frame, GeometryBatch batch, List<PointLight> lights, HousesInView? houses, IWorldTerrainView terrain)
    {
        WaterView water = terrain.LocalWater;
        float outdoorOpacity = 1f - Math.Clamp(frame.Camera.InteriorBlend, 0f, 1f);
        bool suppressed = !BiomeLook.Has(terrain.WorldKind) ||
            water.SwimState == SwimState.Diving ||
            outdoorOpacity < 0.02f;
        bool sampleDue = _biomeParticles.Advance(frame.Dt);
        if (terrain.WorldKind == WorldKind.Dungeon)
        {
            this.DrawAirUnder(in frame, batch, lights);
            return;
        }

        if (suppressed)
        {
            return;
        }

        float tileSize = frame.TileSize;
        if (sampleDue)
        {
            Vector2 centre = frame.Camera.Camera.Position;
            int tx = (int)MathF.Floor(centre.X / tileSize);
            int ty = (int)MathF.Floor(centre.Y / tileSize);
            _biomeParticles.Fade.Observe(frame.Chunks.Generator.SampleTile(tx, ty).Biome);
        }

        ParticleScene scene = new(
            frame.Time, frame.View.Rect, frame.Quality, frame.Sky.Night, frame.Sky.Rain, outdoorOpacity,
            frame.Feel.ReduceMotion, frame.Sky.ReduceFlashes, frame.Wind, frame.LeafWind);
        _biomeParticles.Draw(batch, in scene, lights, frame.Chunks.Buildings, tileSize, houses);
    }
}
