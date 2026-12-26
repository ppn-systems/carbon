// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>One stone of a ledge in the three colours of its rock, lit from the upper left.</summary>
internal static class CliffBlock
{
    /// <summary>Draws a stone: its body, the light on its top and left, the shade on its bottom and right.</summary>
    public static void Add(ChunkMeshBuilder builder, in RectangleF stone, in CliffRock rock, float value = 1f)
    {
        const float P = ArtPixels.Size;
        float x = stone.X;
        float y = stone.Y;
        float w = stone.Width;
        float h = stone.Height;
        if (w < P || h < P)
        {
            return;
        }

        builder.AddRectangle(in stone, CliffRock.Scale(rock.Base, value));
        if (h >= 2f * P && w >= 2f * P)
        {
            // The corners are knocked off: the light runs along the top, the shade along the bottom and the right.
            builder.AddRectangle(new RectangleF(x + P, y, w - (2f * P), P), CliffRock.Scale(rock.Lit, value));
            builder.AddRectangle(new RectangleF(x + P, y + h - P, w - P, P), rock.Seam);
            if (h >= 6f * P)
            {
                builder.AddRectangle(new RectangleF(x, y + P, P, h - (3f * P)), CliffRock.Scale(rock.Lit, value));
                builder.AddRectangle(new RectangleF(x + w - P, y + (2f * P), P, h - (3f * P)), rock.Seam);
            }
        }
    }
}
