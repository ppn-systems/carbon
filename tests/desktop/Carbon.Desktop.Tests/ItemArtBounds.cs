// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text.Json;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Axis-aligned bounds of an item's <c>shapes</c> array in design units. Measures fill geometry only: outlines (which add
/// up to ~0.7 units per side when drawn) are ignored, and polygons are measured from their points (the renderer does not
/// apply <c>rotDeg</c> to polygons). The result is the drawn fill without the outline, so it slightly understates the
/// on-screen size rather than overstating it.
/// </summary>
internal readonly record struct ItemArtBounds(float MinX, float MinY, float MaxX, float MaxY)
{
    public float Width => this.MaxX - this.MinX;

    public float Height => this.MaxY - this.MinY;

    public static ItemArtBounds Measure(JsonElement shapes)
    {
        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;

        void Include(float x0, float y0, float x1, float y1)
        {
            minX = MathF.Min(minX, x0);
            minY = MathF.Min(minY, y0);
            maxX = MathF.Max(maxX, x1);
            maxY = MathF.Max(maxY, y1);
        }

        foreach (JsonElement s in shapes.EnumerateArray())
        {
            string kind = s.GetProperty("kind").GetString()!;
            float rot = Get(s, "rotDeg") * (MathF.PI / 180f);
            float cos = MathF.Abs(MathF.Cos(rot));
            float sin = MathF.Abs(MathF.Sin(rot));
            switch (kind)
            {
                case "polygon":
                    foreach (JsonElement p in s.GetProperty("points").EnumerateArray())
                    {
                        float px = p[0].GetSingle();
                        float py = p[1].GetSingle();
                        Include(px, py, px, py);
                    }

                    break;

                case "capsule" or "line":
                    {
                        float t = Get(s, "thickness", 1.5f) * 0.5f;
                        float x = Get(s, "x");
                        float y = Get(s, "y");
                        float x2 = Get(s, "x2");
                        float y2 = Get(s, "y2");
                        Include(MathF.Min(x, x2) - t, MathF.Min(y, y2) - t, MathF.Max(x, x2) + t, MathF.Max(y, y2) + t);
                        break;
                    }

                case "ellipse":
                    {
                        float rx = Get(s, "rx");
                        float ry = Get(s, "ry");
                        float hx = MathF.Sqrt((rx * cos * rx * cos) + (ry * sin * ry * sin));
                        float hy = MathF.Sqrt((rx * sin * rx * sin) + (ry * cos * ry * cos));
                        Include(Get(s, "x") - hx, Get(s, "y") - hy, Get(s, "x") + hx, Get(s, "y") + hy);
                        break;
                    }

                case "ring":
                    {
                        float r = Get(s, "rx") + (Get(s, "thickness", 1.5f) * 0.5f);
                        Include(Get(s, "x") - r, Get(s, "y") - r, Get(s, "x") + r, Get(s, "y") + r);
                        break;
                    }

                case "rect":
                    {
                        float w = Get(s, "w");
                        float h = Get(s, "h");
                        float cx = Get(s, "x") + (w * 0.5f);
                        float cy = Get(s, "y") + (h * 0.5f);
                        float hx = (w * 0.5f * cos) + (h * 0.5f * sin);
                        float hy = (w * 0.5f * sin) + (h * 0.5f * cos);
                        Include(cx - hx, cy - hy, cx + hx, cy + hy);
                        break;
                    }

                default:
                    throw new InvalidOperationException($"Unknown shape kind '{kind}'.");
            }
        }

        return new ItemArtBounds(minX, minY, maxX, maxY);
    }

    private static float Get(JsonElement shape, string name, float fallback = 0f) =>
        shape.TryGetProperty(name, out JsonElement v) ? v.GetSingle() : fallback;
}
