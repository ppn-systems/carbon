// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// A post or pillar that holds no roof up: the tile it stands on counts as roofed for who walks there, yet the sky reaches
/// its ground, since no roof lies beside it.
/// </summary>
internal static class OpenPillar
{
    public static bool At(ChunkWorld2D world, int tx, int ty)
    {
        ArgumentNullException.ThrowIfNull(world);
        return IsPillar(world, tx, ty)
            && !Roofs(world, tx - 1, ty) && !Roofs(world, tx + 1, ty) && !Roofs(world, tx, ty - 1) && !Roofs(world, tx, ty + 1);
    }

    private static bool IsPillar(ChunkWorld2D world, int tx, int ty) =>
        world.Buildings.TryGetStructure(tx, ty, out StructureTile stands) && stands.Category == StructureCategory.Pillar;

    private static bool Roofs(ChunkWorld2D world, int tx, int ty) =>
        !IsPillar(world, tx, ty) && world.Buildings.Roofs.IsRoofedAt(tx, ty);
}
