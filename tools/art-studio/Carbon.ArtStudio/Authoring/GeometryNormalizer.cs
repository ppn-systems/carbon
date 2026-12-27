// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Carbon.ArtStudio.Authoring;

/// <summary>
/// Normalizes <c>.cvg.json</c> geometry: rounds coordinates, removes duplicate consecutive polygon vertices,
/// ensures consistent winding, and triangulates concave polygons into convex pieces for <c>FillConvexPolygon</c>.
/// </summary>
internal static class GeometryNormalizer
{
    private const float DedupEpsilon = 0.005f;

    public static int NormalizeFile(string filePath)
    {
        string text = File.ReadAllText(filePath);
        JsonObject root = JsonNode.Parse(text)?.AsObject()
            ?? throw new InvalidDataException($"Expected JSON object in '{filePath}'.");

        int changes = 0;
        changes += NormalizeShapeList(root["shapes"] as JsonArray);
        changes += NormalizeShapeList(root["groundShapes"] as JsonArray);
        changes += NormalizeShapeList(root["openShapes"] as JsonArray);
        changes += NormalizeShapeList(root["northShapes"] as JsonArray);
        changes += NormalizeShapeList(root["eastShapes"] as JsonArray);
        changes += NormalizeShapeList(root["westShapes"] as JsonArray);
        changes += NormalizeShapeList(root["canopyShapes"] as JsonArray);
        changes += NormalizeShapeList(root["remnantShapes"] as JsonArray);

        if (root["canopyVariants"] is JsonArray variants)
        {
            foreach (JsonNode? v in variants)
            {
                changes += NormalizeShapeList(v as JsonArray);
            }
        }

        if (root["detailVariants"] is JsonArray details)
        {
            foreach (JsonNode? d in details)
            {
                if (d is JsonObject detailObj)
                {
                    changes += NormalizeShapeList(detailObj["shapes"] as JsonArray);
                }
            }
        }

        JsonSerializerOptions options = new() { WriteIndented = true };
        File.WriteAllText(filePath, root.ToJsonString(options) + "\n");
        return changes;
    }

    private static int NormalizeShapeList(JsonArray? shapes)
    {
        if (shapes is null)
        {
            return 0;
        }

        int splits = 0;
        List<JsonNode?> output = new(shapes.Count);
        foreach (JsonNode? node in shapes)
        {
            if (node is not JsonObject shape)
            {
                output.Add(node?.DeepClone());
                continue;
            }

            RoundNumericFields(shape);
            if (!string.Equals(shape["kind"]?.GetValue<string>(), "polygon", StringComparison.OrdinalIgnoreCase) ||
                shape["points"] is not JsonArray rawPts)
            {
                output.Add(shape.DeepClone());
                continue;
            }

            List<Vector2> pts = ReadPoints(rawPts);
            if (pts.Count < 3)
            {
                continue;
            }

            EnsureClockwiseWinding(pts);
            if (IsConvex(pts))
            {
                shape["points"] = ToJsonArray(pts);
                output.Add(shape.DeepClone());
                continue;
            }

            List<Vector2[]> triangles = TriangulateEarClipping(pts);
            if (triangles.Count == 0)
            {
                shape["points"] = ToJsonArray(pts);
                output.Add(shape.DeepClone());
                continue;
            }

            splits++;
            string? outlineColor = shape["outlineColor"]?.GetValue<string>();
            float outlineThickness = shape["outlineThickness"] is JsonValue otVal && otVal.TryGetValue(out double otD) ? (float)otD : 1.0f;

            foreach (Vector2[] tri in triangles)
            {
                JsonObject piece = shape.DeepClone().AsObject();
                piece["points"] = ToJsonArray(tri);
                _ = piece.Remove("outlineColor");
                _ = piece.Remove("outlineThickness");
                output.Add(piece);
            }

            if (!string.IsNullOrEmpty(outlineColor))
            {
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector2 a = pts[i];
                    Vector2 b = pts[(i + 1) % pts.Count];
                    JsonObject edge = new()
                    {
                        ["kind"] = "line",
                        ["x"] = Math.Round(a.X, 2),
                        ["y"] = Math.Round(a.Y, 2),
                        ["x2"] = Math.Round(b.X, 2),
                        ["y2"] = Math.Round(b.Y, 2),
                        ["thickness"] = Math.Round(outlineThickness, 2),
                        ["color"] = outlineColor,
                    };
                    if (shape["bone"] is JsonNode bone)
                    {
                        edge["bone"] = bone.DeepClone();
                    }

                    if (shape["facing"] is JsonNode facing)
                    {
                        edge["facing"] = facing.DeepClone();
                    }

                    output.Add(edge);
                }
            }
        }

        shapes.Clear();
        foreach (JsonNode? item in output)
        {
            shapes.Add(item);
        }

        return splits;
    }

    private static void RoundNumericFields(JsonObject shape)
    {
        string[] keys = ["x", "y", "x2", "y2", "w", "h", "rx", "ry", "thickness", "outlineThickness", "rotDeg", "shade"];
        foreach (string key in keys)
        {
            if (shape[key] is JsonValue val && val.TryGetValue(out double d))
            {
                shape[key] = Math.Round(d, 2);
            }
        }
    }

    private static List<Vector2> ReadPoints(JsonArray rawPts)
    {
        List<Vector2> pts = new(rawPts.Count);
        foreach (JsonNode? ptNode in rawPts)
        {
            if (ptNode is not JsonArray pair || pair.Count < 2)
            {
                continue;
            }

            float x = MathF.Round((float)pair[0]!.GetValue<double>(), 2);
            float y = MathF.Round((float)pair[1]!.GetValue<double>(), 2);
            Vector2 v = new(x, y);
            if (pts.Count == 0 || Vector2.DistanceSquared(pts[^1], v) > DedupEpsilon * DedupEpsilon)
            {
                pts.Add(v);
            }
        }

        if (pts.Count > 1 && Vector2.DistanceSquared(pts[0], pts[^1]) <= DedupEpsilon * DedupEpsilon)
        {
            pts.RemoveAt(pts.Count - 1);
        }

        return pts;
    }

    private static JsonArray ToJsonArray(IReadOnlyList<Vector2> pts)
    {
        JsonArray arr = [];
        for (int i = 0; i < pts.Count; i++)
        {
            arr.Add(new JsonArray(Math.Round(pts[i].X, 2), Math.Round(pts[i].Y, 2)));
        }

        return arr;
    }

    private static float SignedArea(IReadOnlyList<Vector2> pts)
    {
        float area = 0f;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 a = pts[i];
            Vector2 b = pts[(i + 1) % pts.Count];
            area += (a.X * b.Y) - (b.X * a.Y);
        }

        return area * 0.5f;
    }

    private static void EnsureClockwiseWinding(List<Vector2> pts)
    {
        if (SignedArea(pts) < 0f)
        {
            pts.Reverse();
        }
    }

    private static bool IsConvex(IReadOnlyList<Vector2> pts)
    {
        if (pts.Count < 4)
        {
            return true;
        }

        int sign = 0;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 a = pts[i];
            Vector2 b = pts[(i + 1) % pts.Count];
            Vector2 c = pts[(i + 2) % pts.Count];
            float cross = Cross(b - a, c - b);
            if (MathF.Abs(cross) < 1e-4f)
            {
                continue;
            }

            int s = cross > 0f ? 1 : -1;
            if (sign == 0)
            {
                sign = s;
            }
            else if (sign != s)
            {
                return false;
            }
        }

        return true;
    }

    private static List<Vector2[]> TriangulateEarClipping(List<Vector2> polygon)
    {
        List<Vector2> remaining = [.. polygon];
        List<Vector2[]> tris = [];
        int guard = 0;
        while (remaining.Count > 3 && guard++ < polygon.Count * polygon.Count)
        {
            bool clipped = false;
            for (int i = 0; i < remaining.Count; i++)
            {
                int prev = (i - 1 + remaining.Count) % remaining.Count;
                int next = (i + 1) % remaining.Count;
                Vector2 a = remaining[prev];
                Vector2 b = remaining[i];
                Vector2 c = remaining[next];
                if (Cross(b - a, c - b) <= 1e-4f)
                {
                    continue;
                }

                if (ContainsAnyOther(a, b, c, remaining, prev, i, next))
                {
                    continue;
                }

                tris.Add([a, b, c]);
                remaining.RemoveAt(i);
                clipped = true;
                break;
            }

            if (!clipped)
            {
                break;
            }
        }

        if (remaining.Count == 3)
        {
            tris.Add([remaining[0], remaining[1], remaining[2]]);
        }

        return tris;
    }

    private static bool ContainsAnyOther(Vector2 a, Vector2 b, Vector2 c, List<Vector2> pts, int ia, int ib, int ic)
    {
        for (int k = 0; k < pts.Count; k++)
        {
            if (k == ia || k == ib || k == ic)
            {
                continue;
            }

            if (PointInTriangle(pts[k], a, b, c))
            {
                return true;
            }
        }

        return false;
    }

    private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float c1 = Cross(b - a, p - a);
        float c2 = Cross(c - b, p - b);
        float c3 = Cross(a - c, p - c);
        return c1 >= -1e-4f && c2 >= -1e-4f && c3 >= -1e-4f;
    }

    private static float Cross(Vector2 u, Vector2 v) => (u.X * v.Y) - (u.Y * v.X);
}
