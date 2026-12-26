// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>One stone of a ledge in the three colours of its rock, lit from the upper left.</summary>
internal static class CliffBlock
{
    /// <summary>Draws a whole stone: its body, the light on its top and left, the shade on its bottom and right.</summary>
    public static void Add(ChunkMeshBuilder builder, in RectangleF stone, in CliffRock rock, float value = 1f) =>
        Add(builder, in stone, in stone, in rock, value);

    /// <summary>
    /// Draws the part of a stone that lies within <paramref name="within"/>, so that a stone drawn tile by tile is one stone:
    /// its knocked-off corners and its shaded side stay at its own ends.
    /// </summary>
    public static void Add(ChunkMeshBuilder builder, in RectangleF stone, in RectangleF within, in CliffRock rock, float value = 1f)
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

        Put(builder, in stone, in within, CliffRock.Scale(rock.Base, value));
        if (h >= 2f * P && w >= 2f * P)
        {
            // The corners are knocked off: the light runs along the top, the shade along the bottom and the right.
            Put(builder, new RectangleF(x + P, y, w - (2f * P), P), in within, CliffRock.Scale(rock.Lit, value));
            Put(builder, new RectangleF(x + P, y + h - P, w - P, P), in within, rock.Seam);
            if (h >= 6f * P)
            {
                Put(builder, new RectangleF(x, y + P, P, h - (3f * P)), in within, CliffRock.Scale(rock.Lit, value));
                Put(builder, new RectangleF(x + w - P, y + (2f * P), P, h - (3f * P)), in within, rock.Seam);
            }
        }
    }

    private static void Put(ChunkMeshBuilder builder, in RectangleF part, in RectangleF within, ColorRgba color)
    {
        float left = MathF.Max(part.X, within.X);
        float top = MathF.Max(part.Y, within.Y);
        float right = MathF.Min(part.X + part.Width, within.X + within.Width);
        float bottom = MathF.Min(part.Y + part.Height, within.Y + within.Height);
        if (right > left && bottom > top)
        {
            builder.AddRectangle(new RectangleF(left, top, right - left, bottom - top), color);
        }
    }
}
