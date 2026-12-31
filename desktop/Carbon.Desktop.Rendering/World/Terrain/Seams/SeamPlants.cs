// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Terrain.Seams;

/// <summary>
/// The plants of the ground across a seam that reach over the line, from its own flora decals, in clusters and each
/// wholly inside the cell that bakes it.
/// </summary>
internal static class SeamPlants
{
    // Tile units of the blueprints: a tile is 32, and a plant stands this far from the side at most.
    private const float TileUnits = 32f;
    private const float Margin = 1f;
    private const float Deepest = 9f;

    /// <summary>Stamps into the cell at (<paramref name="x"/>, <paramref name="y"/>) the plants of the other side.</summary>
    public static void Stamp(
        ChunkMeshBuilder builder, float x, float y, float size, in SeamEdge seam, BiomeKind biome, IVectorArtLibrary art)
    {
        BiomeKind other = biome == seam.Weak ? seam.Strong : seam.Weak;
        if ((biome != seam.Weak && biome != seam.Strong) || !art.TryGetBiome((byte)other, out CompiledBiomeArt? plants))
        {
            return;
        }

        // Its own clusters on each side, a tile on from those of the patches.
        ShoreRandom random = new(seam.Seed ^ (biome == seam.Weak ? 0xF10u : 0xF20u));
        int phase = biome == seam.Weak ? 1 : 2;
        if (((seam.Along + phase) % SeamPatches.Spacing) != 0 || !random.Chance(80))
        {
            return;
        }

        foreach (BiomeDecalLayer layer in plants.Ground.DecalLayers)
        {
            if (layer.Field != BiomeDecalField.Flora || layer.Placement == BiomeDecalPlacement.Shore)
            {
                continue;
            }

            StampCluster(builder, x, y, size, in seam, biome, layer, ref random);
            return;
        }
    }

    private static void StampCluster(
        ChunkMeshBuilder builder, float x, float y, float size, in SeamEdge seam, BiomeKind biome, BiomeDecalLayer layer,
        ref ShoreRandom random)
    {
        GroundEdge edge = seam.Edge;

        // Which side of this cell the seam lies on: its west or north one, or the far one.
        bool nearSide = (edge.Inland > 0) == (biome == seam.Weak);
        float middle = random.Next(9, 23);
        for (int i = random.Next(2, 3); i > 0; i--)
        {
            BiomeDecalVariant variant = layer.Variants[random.Next(0, layer.Variants.Length - 1)];
            float along = middle + random.Next(-7, 7);
            float depth = random.Next(0, (int)Deepest);
            float minAlong = edge.Upright ? variant.Min.Y : variant.Min.X;
            float maxAlong = edge.Upright ? variant.Max.Y : variant.Max.X;
            float minAcross = edge.Upright ? variant.Min.X : variant.Min.Y;
            float maxAcross = edge.Upright ? variant.Max.X : variant.Max.Y;
            float alongShift = Held(along - ((minAlong + maxAlong) * 0.5f), Margin - minAlong, TileUnits - Margin - maxAlong);
            float acrossShift = nearSide
                ? Held(depth - minAcross, Margin - minAcross, TileUnits - Margin - maxAcross)
                : Held(TileUnits - depth - maxAcross, Margin - minAcross, TileUnits - Margin - maxAcross);
            float unit = size / TileUnits;
            float dx = edge.Upright ? acrossShift : alongShift;
            float dy = edge.Upright ? alongShift : acrossShift;
            VectorMeshBaker.StampTileShapes(builder, variant.Shapes, x + (dx * unit), y + (dy * unit), size, mirrorX: false);
        }
    }

    // Held to the room there is; a plant wider than the cell stays centred in it.
    private static float Held(float value, float least, float most) =>
        most <= least ? (least + most) * 0.5f : Math.Clamp(value, least, most);
}
