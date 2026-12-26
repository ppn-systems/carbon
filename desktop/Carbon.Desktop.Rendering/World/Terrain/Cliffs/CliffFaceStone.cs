// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Terrain.Shores;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>How far the stones of a south face move at their top and bottom: up to 2 art pixels.</summary>
internal readonly record struct CliffFaceStone(float Top, float Bottom)
{
    /// <summary>
    /// The stone <paramref name="k"/> of the face under the tiles of row <paramref name="line"/>: how far its top lies from
    /// the top of the face (negative is higher) and how far it reaches below the edge of its tile.
    /// </summary>
    public static CliffFaceStone Of(int k, int line)
    {
        uint hash = CliffHash.Of(k, line, 3u);
        return new CliffFaceStone(((int)(hash % 3u) - 1) * ArtPixels.Size, (hash >> 4) % 3u * ArtPixels.Size);
    }
}
