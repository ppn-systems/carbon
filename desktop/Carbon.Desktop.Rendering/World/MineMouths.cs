// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// The mouths of the mines on the surface: what lies before one and the colour of its light tell which kind of mine it
/// leads into (ADR-194 D4). Nothing here stands in anyone's way.
/// </summary>
internal static class MineMouths
{
    private const float LightSpill = 192f;

    // Offsets from the north-west corner of the mouth's tile, in world units.
    private static readonly Dressing[] s_frost =
    [
        new(MapPropKind.IcicleCluster, -18f, 24f, 1f), new(MapPropKind.IcicleCluster, 52f, 30f, 0.8f),
        new(MapPropKind.FrozenBones, -6f, 48f, 0.9f),
    ];

    private static readonly Dressing[] s_sand =
    [
        new(MapPropKind.BuriedPillar, -22f, 26f, 1f), new(MapPropKind.SandDrift, 50f, 34f, 1.1f),
        new(MapPropKind.SandDrift, -4f, 46f, 0.9f),
    ];

    private static readonly Dressing[] s_bog =
    [
        new(MapPropKind.CaveRoots, -18f, 24f, 1.1f), new(MapPropKind.GlowCaps, 52f, 30f, 1f),
        new(MapPropKind.GlowCaps, -10f, 48f, 0.7f),
    ];

    private static readonly Dressing[] s_ember =
    [
        new(MapPropKind.BasaltShards, -20f, 24f, 1f), new(MapPropKind.EmberCrack, 16f, 50f, 1f),
        new(MapPropKind.BasaltShards, 52f, 30f, 0.7f),
    ];

    private static readonly ColorRgba s_stoneLight = new(255, 180, 100);
    private static readonly ColorRgba s_frostLight = new(140, 204, 255);
    private static readonly ColorRgba s_sandLight = new(255, 205, 110);
    private static readonly ColorRgba s_bogLight = new(96, 232, 170);
    private static readonly ColorRgba s_emberLight = new(255, 102, 56);

    /// <summary>Draws what lies before the mouths in view, on the ground.</summary>
    public static void Draw(
        GeometryBatch batch, ChunkWorld2D world, ReadOnlySpan<(int Tx, int Ty)> entrances, IVectorArtLibrary? library,
        in ViewBounds view)
    {
        ArgumentNullException.ThrowIfNull(world);
        ViewBounds reach = view.Grown(LightSpill);
        for (int i = 0; i < entrances.Length; i++)
        {
            (int tx, int ty) = entrances[i];
            Vector2 corner = new(tx * world.TileSize, ty * world.TileSize);
            if (!reach.Holds(corner))
            {
                continue;
            }

            foreach (Dressing thing in DressingOf(KindAt(world, tx, ty)))
            {
                MapProp prop = MapProp.Create(
                    thing.Prop, tx, ty, corner.X + thing.X, corner.Y + thing.Y, 14f, false, 0u, 0u, thing.Scale);
                VectorPropRenderer.DrawGround(batch, in prop, library);
            }
        }
    }

    /// <summary>Adds the glow of the mouths in view, each in the colour of its mine.</summary>
    public static void Collect(
        List<PointLight> lights, ChunkWorld2D world, ReadOnlySpan<(int Tx, int Ty)> entrances, in ViewBounds view,
        bool collectLights)
    {
        ArgumentNullException.ThrowIfNull(lights);
        ArgumentNullException.ThrowIfNull(world);
        if (!collectLights)
        {
            return;
        }

        float tileSize = world.TileSize;
        ViewBounds reach = view.Grown(LightSpill);
        for (int i = 0; i < entrances.Length; i++)
        {
            (int tx, int ty) = entrances[i];
            Vector2 middle = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            if (reach.Holds(middle))
            {
                lights.Add(new PointLight(middle + new Vector2(8f, 0f), 92f, LightOf(KindAt(world, tx, ty)), 0.72f));
            }
        }
    }

    private static MineKind KindAt(ChunkWorld2D world, int tileX, int tileY)
    {
        if (world.Generator.Caves is not { } caves)
        {
            return MineKind.Stone;
        }

        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile(tileX, tileY);
        CaveEntranceSite site = caves.GetCell(cellX, cellY);
        return site.Exists ? MineCatalog.Shipped.KindOf(site.SurfaceBiome) : MineKind.Stone;
    }

    private static ReadOnlySpan<Dressing> DressingOf(MineKind mine) => mine switch
    {
        MineKind.Frost => s_frost,
        MineKind.Sand => s_sand,
        MineKind.Bog => s_bog,
        MineKind.Ember => s_ember,
        MineKind.Stone or _ => default,
    };

    private static ColorRgba LightOf(MineKind mine) => mine switch
    {
        MineKind.Frost => s_frostLight,
        MineKind.Sand => s_sandLight,
        MineKind.Bog => s_bogLight,
        MineKind.Ember => s_emberLight,
        MineKind.Stone or _ => s_stoneLight,
    };

    private readonly record struct Dressing(MapPropKind Prop, float X, float Y, float Scale);
}
