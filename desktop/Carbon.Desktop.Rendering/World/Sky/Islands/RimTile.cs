// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>A tile of land with open sky below it, found from the world and never from the view.</summary>
/// <param name="X">Tile column.</param>
/// <param name="Y">Tile row.</param>
/// <param name="Shape">How the land ends.</param>
/// <param name="Biome">What the land is.</param>
/// <param name="OpenWest">No rim tile joins it on the west.</param>
/// <param name="OpenEast">No rim tile joins it on the east.</param>
internal readonly record struct RimTile(int X, int Y, RimShape Shape, BiomeKind Biome, bool OpenWest, bool OpenEast)
{
    /// <summary>Returns the first art pixel row under the land in an art pixel column of the tile.</summary>
    public int LipRow(int column, float cell, float tileSize) => (int)System.MathF.Round(this.LipAt((column + 0.5f) * cell, tileSize) / cell);

    /// <summary>Returns how far down the land reaches at a world coordinate inside the tile's columns.</summary>
    public float LipAt(float worldX, float tileSize)
    {
        float along = System.Math.Clamp(worldX - (this.X * tileSize), 0f, tileSize);
        return this.Shape switch
        {
            RimShape.SlopeEast => ((this.Y + 1) * tileSize) - along,
            RimShape.SlopeWest => (this.Y * tileSize) + along,
            RimShape.Straight or _ => (this.Y + 1) * tileSize,
        };
    }
}
