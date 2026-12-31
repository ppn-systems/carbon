// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// The mouths of the mines on the surface: what lies before one and the colour of its light tell which kind of mine it
/// leads into (ADR-194 D4). Nothing here stands in anyone's way.
/// </summary>
internal static class MineMouths
{
    private const float LightSpill = 192f;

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

            foreach (MineDressing thing in LookAt(world, tx, ty).Dressing)
            {
                MapProp prop = MapProp.Create(
                    thing.Prop,
                    new PropSite((tx, ty), new Vector2(corner.X + thing.X, corner.Y + thing.Y)),
                    14f,
                    isSolid: false,
                    default,
                    thing.Scale);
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
                lights.Add(new PointLight(middle + new Vector2(8f, 0f), 92f, LookAt(world, tx, ty).MouthLight, 0.72f));
            }
        }
    }

    private static MineLook LookAt(ChunkWorld2D world, int tileX, int tileY) =>
        MineLooks.Of(world.Generator.Caves?.MineOfTile(tileX, tileY) ?? MineKind.Stone);
}
