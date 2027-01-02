// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Terrain.Seams;
using Carbon.App.Rendering.World.Terrain.Shores.Edges;
using Carbon.App.Rendering.World.Terrain.Underground;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.App.Rendering.World.Terrain.Baking;

/// <summary>
/// The lands of the underworld round the chunk being baked, read once on a coarse grid, so that two lands can mix over some
/// tiles where they meet (ADR-227). Everything is a function of world coordinates, so chunks agree at their seams.
/// </summary>
internal sealed class DeepGround
{
    /// <summary>How far round a place the lands are read that mix there, in tiles.</summary>
    public const int Spread = 4;

    /// <summary>How many places a mix is read at.</summary>
    public const int Samples = 5;

    // How far outside the chunk the grid goes, and the tiles between two of its points.
    private const int Border = 10;
    private const int Step = 2;
    private const int Side = ((Chunk2D.Size + (2 * Border)) / Step) + 1;
    private const uint JitterSalt = 79u;

    // How far the waves and the ripples of a border move it, in picture units.
    private const float Wave = 88f;
    private const float Ripple = 26f;

    private readonly BiomeKind[] _lands = new BiomeKind[Side * Side];
    private int _left;
    private int _top;

    /// <summary>Gets whether a biome is the ground of one of the four lands.</summary>
    public static bool IsLand(BiomeKind biome) =>
        biome is BiomeKind.GlowcapForest or BiomeKind.SunlessShore or BiomeKind.CrystalForest or BiomeKind.SeaOfFire;

    /// <summary>Reads the lands round the chunk whose north west tile is (<paramref name="baseX"/>, <paramref name="baseY"/>).</summary>
    public void Begin(UnderworldWorldGenerator generator, int baseX, int baseY)
    {
        ArgumentNullException.ThrowIfNull(generator);
        _left = baseX - Border;
        _top = baseY - Border;
        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < Side; x++)
            {
                _lands[(y * Side) + x] = generator.RegionAt(_left + (x * Step), _top + (y * Step));
            }
        }
    }

    /// <summary>Gets the land at a tile, as the nearest point of the grid has it.</summary>
    public BiomeKind At(int tileX, int tileY)
    {
        int x = Math.Clamp((tileX - _left + (Step / 2)) / Step, 0, Side - 1);
        int y = Math.Clamp((tileY - _top + (Step / 2)) / Step, 0, Side - 1);
        return _lands[(y * Side) + x];
    }

    /// <summary>Gets the land of the <paramref name="index"/>th place of the mix round a tile corner.</summary>
    public BiomeKind Sample(int cornerX, int cornerY, int index) => index switch
    {
        1 => this.At(cornerX - Spread, cornerY - (Spread / 2)),
        2 => this.At(cornerX + (Spread / 2), cornerY - Spread),
        3 => this.At(cornerX + Spread, cornerY + (Spread / 2)),
        4 => this.At(cornerX - (Spread / 2), cornerY + Spread),
        _ => this.At(cornerX, cornerY),
    };

    /// <summary>
    /// Gets the land at a point of the floor, in the units the pictures are drawn in. The point is moved by waves of a few
    /// tiles and by the line of a seam before the land is read, so that the border of two lands lies in ragged patches and
    /// never along the sides of tiles.
    /// </summary>
    public BiomeKind Under(float x, float y)
    {
        int pixelX = (int)MathF.Floor(x / ArtPixels.Size);
        int pixelY = (int)MathF.Floor(y / ArtPixels.Size);
        float line = SeamLine.Offset(pixelX, pixelY) * ArtPixels.Size;
        float movedX = x + (Wave * ShoreLine.Noise(pixelX, pixelY, 48, 0xDEE1u)) + (Ripple * ShoreLine.Noise(pixelX, pixelY, 14, 0xDEE2u)) + line;
        float movedY = y + (Wave * ShoreLine.Noise(pixelX, pixelY, 48, 0xDEE3u)) + (Ripple * ShoreLine.Noise(pixelX, pixelY, 14, 0xDEE4u)) - line;
        return this.At((int)MathF.Floor(movedX / TileCanvas.Side), (int)MathF.Floor(movedY / TileCanvas.Side));
    }

    /// <summary>
    /// Gets the land a tile takes its marks and its rock from: that of a place a few tiles off, its own for each tile, so
    /// that the marks of two lands lie among each other along their border.
    /// </summary>
    public BiomeKind Mixed(int tileX, int tileY)
    {
        uint draw = CellHash.Of(tileX, tileY, JitterSalt);
        return this.At(tileX + (int)(draw % ((2 * Spread) + 1)) - Spread, tileY + (int)((draw >> 8) % ((2 * Spread) + 1)) - Spread);
    }
}
