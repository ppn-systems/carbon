// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Topography;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>A rock face hanging under the edge a-b, which may be slanted.</summary>
internal static class CliffFacePainter
{
    public static void Add(ChunkMeshBuilder builder, Vector2 a, Vector2 b, int wtx, int wty, in CliffRock rock, ColorRgba ground)
    {
        const float H = TopographyRules.CliffFaceHeight;
        float span = b.X - a.X;
        int from = wtx * 32;
        CliffSlab.Add(builder, a, b, 0f, 1f, 0f, H - 6f, rock.Base);
        for (int k = (from / CliffColumns.Pitch) - 2; CliffColumns.Start(k, wty, 1) < from + 32f; k++)
        {
            float start = CliffColumns.Start(k, wty, 1) - from;
            float end = CliffColumns.Start(k + 1, wty, 1) - from;
            float t0 = MathF.Max(start, 0f) / 32f;
            float t1 = MathF.Min(end, 32f) / 32f;
            if (t1 <= t0)
            {
                continue;
            }

            // Each column is a boulder: its foot higher or lower than the next, its corners knocked off.
            uint h = CliffHash.Of(k, wty, 3);
            float depth = H - 5f + (h % 7u);
            float corner = 2f / span;
            ColorRgba body = CliffRock.Scale(rock.Base, CliffColumns.Value(k, wty, 1));
            ColorRgba under = CliffRock.Mix(body, rock.Seam, 0.45f);
            CliffSlab.Add(builder, a, b, t0, t1, 0f, depth - 2f, body);
            CliffSlab.Add(builder, a, b, MathF.Min(t0 + corner, t1), MathF.Max(t1 - corner, t0), depth - 2f, 2f, under);
            CliffSlab.Add(builder, a, b, t0, t1, depth - 5f, 3f, under);
            if (start >= 0f)
            {
                float crown = 2f + ((h >> 4) % 3u);
                CliffSlab.Add(builder, a, b, MathF.Min(t0 + (corner * 0.5f), t1), MathF.Min(t0 + (corner * (2f + ((h >> 6) % 3u))), t1), crown, 2f, rock.Lit);
                CliffSlab.Add(builder, a, b, MathF.Min(t0 + (corner * 0.5f), t1), MathF.Min(t0 + (corner * 1.5f), t1), crown + 2f, 2f + ((h >> 8) % 3u), rock.Lit);
                if (CliffColumns.HasSeam(k))
                {
                    CliffSlab.Add(builder, a, b, t0, MathF.Min(t0 + (corner * 0.75f), t1), (h >> 10) % 4u, depth - 3f, rock.Seam);
                }
            }

            // Short shelves at uneven heights lie level, on slopes too: a lip catching the light over its shadow.
            uint ledge = h >> 12;
            if (ledge % 3u != 0u)
            {
                float left = MathF.Max(start + ((ledge >> 2) % 5u), 0f) / 32f;
                float width = MathF.Min(4f + ((ledge >> 5) % 5u), (t1 - left) * 32f);
                if (width >= 3f)
                {
                    Vector2 at = Vector2.Lerp(a, b, left) + new Vector2(0f, 4f + ((ledge >> 8) % 5u));
                    builder.AddRectangle(new RectangleF(at.X, at.Y, width, 1.5f), rock.Lit);
                    builder.AddRectangle(new RectangleF(at.X + 1f, at.Y + 1.5f, width - 1f, 1.5f), rock.Seam);
                }
            }
        }

        // The lip: the upper ground runs to the edge and hangs over it in uneven groups, or not at all.
        CliffSlab.Add(builder, a, b, 0f, 1f, -1f, 2f, CliffRock.Scale(ground, 0.86f));
        uint lip = CliffHash.Of(wtx, wty, 2);
        for (int i = 0; i < 2; i++)
        {
            float bump = ((i * 16) + ((lip >> (i * 6)) % 9u)) / 32f;
            CliffSlab.Add(builder, a, b, bump, bump + ((3f + ((lip >> (20 + i)) % 5u)) / span), 0f, 2f, rock.TuftLit);
        }

        int tufts = (int)(lip % 4u);
        float x = 1f + ((lip >> 4) % 14u);
        for (int i = 0; i < tufts && x < 27f; i++)
        {
            float width = 3f + ((lip >> (8 + (i * 5))) % 3u);
            float length = 2f + ((lip >> (10 + (i * 5))) % 6u);
            float t0 = x / 32f;
            CliffSlab.Add(builder, a, b, t0, t0 + (width / span), 0f, length, CliffRock.Scale(ground, 0.86f));
            CliffSlab.Add(builder, a, b, t0, t0 + (width * 0.5f / span), -1f, length - 1f, CliffRock.Scale(ground, 1.08f));
            x += width + ((lip >> (13 + (i * 5))) % 3u);
        }
    }
}
