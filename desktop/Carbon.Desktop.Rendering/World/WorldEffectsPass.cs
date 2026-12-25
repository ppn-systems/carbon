// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Draws what hangs over the figures and canopies: the effects of structures and their lights, the sky foreground of a
/// town, the particles of the biome, debris, swing ribbons and the fishing line (SRP).
/// </summary>
internal sealed class WorldEffectsPass
{
    private readonly VisibleStructureEffectIndex _structureEffects = new();
    private readonly BiomeParticleField _biomeParticles = new();

    /// <summary>Forgets the structures of the world left behind.</summary>
    public void Reset() => _structureEffects.Reset();

    /// <summary>Gets or sets whether cast effects hold their shape and only fade (the player's Reduce Motion).</summary>
    public bool ReduceMotion { get; set; }

    public void Draw(
        GeometryBatch batch,
        IWorldReadModel world,
        ChunkWorld2D chunkWorld,
        CameraRig2D cameraRig,
        GraphicsQuality quality,
        Atmosphere atmosphere,
        List<PointLight> lights,
        RoofRenderer? roofs,
        CombatFeedbackTracker feedback,
        float frameDt,
        float animTime,
        float petalDrift,
        float minX,
        float minY,
        float maxX,
        float maxY)
    {
        float tileSize = chunkWorld.TileSize;
        Vector2 playerPos = world.LocalPlayerInterpolatedPosition;
        _structureEffects.Refresh(chunkWorld);
        bool collectLights = atmosphere.Gloom > 0.02f;

        if (world.WorldKind == Contracts.Common.WorldKind.TownHub)
        {
            SkyCloudRenderer.DrawSkyForegroundAtmosphere(batch, chunkWorld, lights, tileSize, minX, maxX, minY, maxY, animTime, atmosphere.Night, atmosphere.Rain, petalDrift, _structureEffects.GetSpan(StructureKind.RoofPillar));
        }

        // Ambient particles of the biome under the camera (BiomeParticles): none in town hubs or while submerged.
        this.DrawBiomeParticles(batch, world, chunkWorld, cameraRig, quality, atmosphere, lights, roofs, frameDt, animTime, minX, minY, maxX, maxY);

        feedback.DrawDebrisParticles(batch);
        RiftView rift = world.Rift;
        WorldActorRenderer.DrawActionTrails(batch, world, world, playerPos, this.ReduceMotion);
        CampfireRenderer.DrawVisibleCampfires(batch, _structureEffects.GetSpan(StructureKind.Campfire), lights, tileSize, minX, maxX, minY, maxY, animTime, collectLights);
        FurnaceGlowRenderer.DrawVisibleFurnaces(batch, _structureEffects.GetSpan(StructureKind.Furnace), lights, tileSize, minX, maxX, minY, maxY, animTime, collectLights);
        TorchFlameRenderer.DrawVisibleTorches(batch, _structureEffects.GetSpan(StructureKind.StandingTorch), _structureEffects.GetSpan(StructureKind.WallTorch), lights, tileSize, minX, maxX, minY, maxY, animTime, collectLights);
        RiftTorchRenderer.Draw(batch, in rift, playerPos, lights, tileSize, minX, maxX, minY, maxY, animTime, collectLights);
        CookingPotEffectRenderer.DrawVisibleCookingPots(batch, _structureEffects.GetSpan(StructureKind.CookingPot), lights, tileSize, minX, maxX, minY, maxY, animTime, collectLights);
        WaystoneEffectRenderer.DrawVisibleWaystones(batch, _structureEffects.GetSpan(StructureKind.Waystone), lights, tileSize, minX, maxX, minY, maxY, animTime, collectLights);
        CavePortalLights.Collect(lights, _structureEffects.GetSpan(StructureKind.CaveEntrance), _structureEffects.GetSpan(StructureKind.CaveExit), tileSize, minX, maxX, minY, maxY, collectLights);
        AirshipBalloonRenderer.DrawVisibleBalloons(batch, _structureEffects.GetSpan(StructureKind.AirshipBalloon), lights, tileSize, minX, maxX, minY, maxY, animTime, atmosphere.Night, atmosphere.Rain);
        FishingLineRenderer.Draw(batch, world.LocalFishing, playerPos, tileSize, animTime);
    }

    private void DrawBiomeParticles(
        GeometryBatch batch,
        IWorldReadModel world,
        ChunkWorld2D chunkWorld,
        CameraRig2D cameraRig,
        GraphicsQuality quality,
        Atmosphere atmosphere,
        List<PointLight> lights,
        RoofRenderer? roofs,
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
        bool sampleDue = _biomeParticles.Advance(frameDt, WindField.Strength(animTime, atmosphere.Rain));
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
            _biomeParticles.Observe(chunkWorld.Generator.SampleTile(tx, ty).Biome);
        }

        _biomeParticles.Draw(batch, animTime, new Vector2(minX, minY), new Vector2(maxX, maxY), quality, atmosphere.Night, lights, outdoorOpacity, chunkWorld.Buildings, tileSize, roofs);
    }
}
