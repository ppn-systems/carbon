// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Text.Json;

namespace Carbon.Maps.Worlds;

/// <summary>The rectangle of world tiles a hand-crafted map is drawn on.</summary>
/// <param name="OriginX">World tile X of grid column 0.</param>
/// <param name="OriginY">World tile Y of grid row 0.</param>
/// <param name="Width">Width in tiles.</param>
/// <param name="Height">Height in tiles.</param>
internal readonly record struct HandCraftedMapArea(int OriginX, int OriginY, int Width, int Height)
{
    /// <summary>Gets the number of tiles.</summary>
    public int TileCount => this.Width * this.Height;

    /// <summary>Reads <c>originX</c>, <c>originY</c>, <c>width</c> and <c>height</c> of a map document.</summary>
    /// <exception cref="InvalidDataException">The map has no positive dimensions.</exception>
    public static HandCraftedMapArea Read(JsonElement root, string mapId)
    {
        int originX = root.GetProperty("originX").GetInt32();
        int originY = root.GetProperty("originY").GetInt32();
        int width = root.GetProperty("width").GetInt32();
        int height = root.GetProperty("height").GetInt32();
        if (width <= 0 || height <= 0)
        {
            throw new InvalidDataException($"Hand-crafted map '{mapId}' must have positive dimensions (got {width}x{height}).");
        }

        return new HandCraftedMapArea(originX, originY, width, height);
    }

    /// <summary>Gets the row-major place of a world tile in the grid, when the map covers it.</summary>
    public bool TryIndexOf(int worldX, int worldY, out int index)
    {
        int lx = worldX - this.OriginX;
        int ly = worldY - this.OriginY;
        bool isInside = (uint)lx < (uint)this.Width && (uint)ly < (uint)this.Height;
        index = isInside ? (ly * this.Width) + lx : -1;
        return isInside;
    }
}
