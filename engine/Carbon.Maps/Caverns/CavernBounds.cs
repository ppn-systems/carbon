// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Caverns;

/// <summary>The box, in tiles from the entrance, outside which a chamber or a tunnel opens nothing.</summary>
internal readonly record struct CavernBounds(float MinX, float MaxX, float MinY, float MaxY)
{
    public bool Contains(float x, float y) => x >= this.MinX && x <= this.MaxX && y >= this.MinY && y <= this.MaxY;
}
