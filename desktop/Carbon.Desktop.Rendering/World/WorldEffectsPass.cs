// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Moments;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Draws the moments at a player's feet, and what hangs over the figures and canopies: the cave portals and balloons, the sky foreground of a
/// town, the particles of the biome, debris, swing ribbons and the fishing line (SRP).
/// </summary>
internal sealed class WorldEffectsPass
{
    private readonly VisibleStructureEffectIndex _structureEffects = new(
        StructureKind.CaveEntrance, StructureKind.CaveExit, StructureKind.AirshipBalloon);
    private readonly BiomeParticleField _biomeParticles = new();
    private readonly AirshipBalloonRenderer _balloons = new();

    private readonly MomentEffects _moments = new();

    /// <summary>Forgets the biome and the moments of the world left behind.</summary>
    public void Reset()
    {
        _biomeParticles.Fade.Forget();
        _moments.Breakthroughs.Reset();
    }

    /// <summary>Gets or sets whether cast effects hold their shape and only fade (the player's Reduce Motion).</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets or sets the player's Reduce Flashes setting.</summary>
    public bool ReduceFlashes { get; set; }

    /// <summary>Draws what a moment paints on the ground, before the figures, and adds its light.</summary>
    public void DrawGround(GeometryBatch batch, IWorldReadModel world, GraphicsQuality quality, List<PointLight> lights, float frameDt)
    {
        _moments.ReduceMotion = this.ReduceMotion;
        _moments.ReduceFlashes = this.ReduceFlashes;
        bool low = quality == GraphicsQuality.Low;
        _moments.DrawGround(batch, world, low, lights, frameDt);
        if (EffectLights.Allowed(low, this.ReduceFlashes))
        {
            CastLights.Collect(lights, world);
            FireworkLights.Collect(lights, world);
        }
    }

    public void Draw(
        GeometryBatch batch,
        IWorldReadModel world,
        ChunkWorld2D chunkWorld,
        CameraRig2D cameraRig,
        GraphicsQuality quality,
        in SkyFrame sky,
        List<PointLight> lights,
        HousesInView? houses,
        CombatFeedbackTracker feedback,
        float frameDt,
        float animTime,
        TownSky townSky,
        bool steadyFlames,
        HeroSight sight,
        float minX,
        float minY,
        float maxX,
        float maxY)
    {
        float tileSize = chunkWorld.TileSize;
        Vector2 playerPos = world.LocalPlayerInterpolatedPosition;
        _ = _structureEffects.Refresh(chunkWorld);
        bool collectLights = sky.Gloom > 0.02f;

        if (world.WorldKind == Contracts.Common.WorldKind.TownHub)
        {
            townSky.DrawAbove(batch, chunkWorld, lights);
        }

        // Ambient particles of the biome under the camera (BiomeParticles): none in town hubs or while submerged.
        this.DrawBiomeParticles(batch, world, chunkWorld, cameraRig, quality, in sky, lights, houses, frameDt, animTime, minX, minY, maxX, maxY);

        _moments.DrawAir(batch);
        feedback.DrawDebrisParticles(batch);
        WorldActorRenderer.DrawActionTrails(batch, world, world, playerPos, this.ReduceMotion, this.ReduceFlashes);
        CavePortalLights.Collect(lights, _structureEffects.GetSpan(StructureKind.CaveEntrance), _structureEffects.GetSpan(StructureKind.CaveExit), tileSize, minX, maxX, minY, maxY, collectLights);
        _balloons.Draw(batch, _structureEffects.GetSpan(StructureKind.AirshipBalloon), lights, tileSize, minX, maxX, minY, maxY, animTime, sky.Night, sky.Rain, this.ReduceMotion || quality == GraphicsQuality.Low, steadyFlames, sight);
    }

    private void DrawBiomeParticles(
        GeometryBatch batch,
        IWorldReadModel world,
        ChunkWorld2D chunkWorld,
        CameraRig2D cameraRig,
        GraphicsQuality quality,
        in SkyFrame sky,
        List<PointLight> lights,
        HousesInView? houses,
        float frameDt,
        float animTime,
        float minX,
        float minY,
        float maxX,
        float maxY)
    {
        WaterView water = world.LocalWater;
        float outdoorOpacity = 1f - Math.Clamp(cameraRig.InteriorBlend, 0f, 1f);
        bool suppressed = !WorldSceneRenderer.HasBiomeLook(world.WorldKind) ||
            water.SwimState == SwimState.Diving ||
            outdoorOpacity < 0.02f;
        bool sampleDue = _biomeParticles.Advance(frameDt);
        if (suppressed)
        {
            return;
        }

        float tileSize = chunkWorld.TileSize;
        if (sampleDue)
        {
            Vector2 centre = cameraRig.Camera.Position;
            int tx = (int)MathF.Floor(centre.X / tileSize);
            int ty = (int)MathF.Floor(centre.Y / tileSize);
            _biomeParticles.Fade.Observe(chunkWorld.Generator.SampleTile(tx, ty).Biome);
        }

        ParticleScene scene = new(
            animTime, new RectangleF(minX, minY, maxX - minX, maxY - minY), quality, sky.Night, sky.Rain, outdoorOpacity,
            this.ReduceMotion, sky.ReduceFlashes);
        _biomeParticles.Draw(batch, in scene, lights, chunkWorld.Buildings, tileSize, houses);
    }
}
