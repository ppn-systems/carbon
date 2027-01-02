// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Atmospherics.Dread;

/// <summary>
/// A shape at the edge of sight: tall, with arms that hang past its knees and no face. It steps out from behind the rock,
/// stands still facing the hero, turns, and steps behind the rock again. On the ground layer, so that everything that
/// stands is drawn over it.
/// </summary>
internal static class ShapeSign
{
    /// <summary>When it has stepped out and stands.</summary>
    public const float Stands = 0.8f;

    /// <summary>When it turns to go.</summary>
    public const float Goes = 2.6f;

    private static readonly ColorRgba s_core = new(0x03, 0x02, 0x06, 0xE6);
    // Its edge melts into the dark around it.
    private static readonly ColorRgba s_melt = new(0x03, 0x02, 0x06, 0x48);

    // Runs of the body as (row from the top, first block, blocks), seen from the front.
    private static ReadOnlySpan<sbyte> Front =>
    [
        -2, 1, 2, -1, 0, 4, 0, 0, 4, 1, -1, 4, 2, -1, 4, 3, -2, 4, 4, -1, 2,
        5, -5, 11, 6, -5, 11, 7, -6, 2, 7, -3, 7, 7, 5, 2,
        8, -6, 2, 8, -2, 5, 8, 5, 2, 9, -6, 2, 9, -2, 5, 9, 5, 2,
        10, -6, 1, 10, -1, 3, 10, 6, 1, 11, -6, 1, 11, -2, 5, 11, 6, 1,
        12, -6, 1, 12, -2, 2, 12, 1, 2, 12, 6, 1, 13, -6, 1, 13, -2, 2, 13, 1, 2, 13, 6, 1,
        14, -6, 1, 14, -2, 1, 14, 2, 1, 14, 6, 1, 15, -7, 2, 15, -2, 1, 15, 2, 1, 15, 6, 2,
        16, -7, 1, 16, -5, 1, 16, -2, 1, 16, 2, 1, 16, 5, 1, 16, 7, 1,
        17, -2, 1, 17, 2, 1, 18, -2, 1, 18, 2, 1, 19, -3, 2, 19, 2, 2,
    ];

    // The same seen from the side, going east: stooped, one arm ahead, mid stride.
    private static ReadOnlySpan<sbyte> Side =>
    [
        0, 4, 3, 1, 3, 5, 2, 3, 5, 3, 2, 5, 4, 2, 2, 5, -2, 5, 6, -3, 7, 7, -3, 7,
        8, -3, 5, 8, 3, 2, 9, -3, 5, 9, 4, 1, 10, -4, 1, 10, -2, 4, 10, 4, 1,
        11, -4, 1, 11, -2, 4, 11, 5, 1, 12, -4, 1, 12, -2, 4, 12, 5, 1,
        13, -4, 1, 13, -2, 2, 13, 1, 2, 13, 5, 1, 14, -5, 1, 14, -3, 2, 14, 2, 2, 14, 5, 2,
        15, -5, 2, 15, -3, 1, 15, 3, 1, 15, 6, 1, 16, -4, 1, 16, 3, 1,
        17, -4, 1, 17, 4, 1, 18, -5, 1, 18, 4, 1, 19, -5, 2, 19, 4, 2,
    ];

    /// <summary>
    /// Draws the shape as it is now. Its place is where it stands; <see cref="Sign.Toward"/> points to the rock it comes
    /// out of and goes behind.
    /// </summary>
    public static void Draw(GeometryBatch batch, in Sign sign, float tileSize, float pixel)
    {
        float shown = Math.Clamp(MathF.Min(sign.Age / 0.4f, (sign.Seconds - sign.Age) / 0.3f), 0f, 1f);
        if (shown <= 0f)
        {
            return;
        }

        // Out of the rock, a long stillness, and back behind it.
        int way = sign.Toward.X < 0f ? -1 : 1;
        bool still = sign.Age >= Stands && sign.Age < Goes;
        float behind = sign.Age < Stands
            ? 1f - (sign.Age / Stands)
            : Math.Clamp((sign.Age - Goes) / Math.Max(0.1f, sign.Seconds - Goes), 0f, 1f);
        float block = pixel * 2f;
        Vector2 at = WildPixels.Snap(sign.Place + new Vector2(way * behind * tileSize * 1.6f, tileSize * 0.5f), pixel);

        // Nothing of it is seen past the face of the rock.
        float rock = sign.Place.X + (way * tileSize * 0.5f);
        ReadOnlySpan<sbyte> body = still ? Front : Side;
        int faces = sign.Age < Stands ? -way : way;
        Runs(batch, body, at, block, still ? 1 : faces, rock, way, 1, Fade(s_melt, shown));
        Runs(batch, body, at, block, still ? 1 : faces, rock, way, 0, Fade(s_core, shown));
    }

    private static void Runs(
        GeometryBatch batch, ReadOnlySpan<sbyte> body, Vector2 at, float block, int faces, float rock, int way, int grown, ColorRgba color)
    {
        for (int i = 0; i + 2 < body.Length; i += 3)
        {
            int first = faces > 0 ? body[i + 1] : -body[i + 1] - body[i + 2];
            float left = at.X + ((first - grown) * block);
            float right = at.X + ((first + body[i + 2] + grown) * block);
            if (way > 0)
            {
                right = Math.Min(right, rock);
            }
            else
            {
                left = Math.Max(left, rock);
            }

            if (right > left)
            {
                float top = at.Y + ((body[i] - 20 - grown) * block);
                batch.FillRectangle(new RectangleF(left, top, right - left, block * (1 + (2 * grown))), color);
            }
        }
    }

    private static ColorRgba Fade(ColorRgba color, float share) => new(color.R, color.G, color.B, (byte)(color.A * share));
}
