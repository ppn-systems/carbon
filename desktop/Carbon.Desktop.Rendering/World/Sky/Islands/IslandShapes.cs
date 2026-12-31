// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Sky.Motes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>
/// The shapes that hang from each chunk's rim, made once on the art pixel of <see cref="SkyView.Unit"/>, so no zoom of
/// the camera changes or remakes them.
/// </summary>
internal sealed class IslandShapes(SkyAtlas atlas)
{
    private readonly RockBaker _rock = new();

    public ChunkSky At(ChunkWorld2D world, int chunkX, int chunkY, float tileSize, float unit)
    {
        ArgumentNullException.ThrowIfNull(world);
        ChunkSky sky = atlas.At(world, chunkX, chunkY);
        if (sky.BakedUnit != unit)
        {
            _rock.Bake(sky, world, unit, tileSize);
            FallBaker.Bake(sky, world, unit, tileSize);
            sky.BakedUnit = unit;
        }

        return sky;
    }
}
