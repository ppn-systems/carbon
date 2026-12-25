// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;

namespace Carbon.Maps.Networking.Columns;

/// <summary>The tile a received index names; an index outside the chunk is dropped.</summary>
internal static class LocalTile
{
    public static bool TryGet(int index, out int localX, out int localY)
    {
        localX = index & Chunk2D.SizeMask;
        localY = index >> Chunk2D.SizeBits;
        return (uint)index < Chunk2D.Size * Chunk2D.Size;
    }
}
