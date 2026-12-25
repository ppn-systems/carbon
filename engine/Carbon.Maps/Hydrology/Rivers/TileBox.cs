// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>Tiles of one region, both ends included; empty when a minimum lies past its maximum.</summary>
internal readonly record struct TileBox(int MinX, int MaxX, int MinY, int MaxY)
{
    public bool IsEmpty => this.MinX > this.MaxX || this.MinY > this.MaxY;
}
