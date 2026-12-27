// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

namespace Carbon.ArtStudio.Authoring;

/// <summary>
/// Expands high-level authoring primitives (<c>bevelPolygon</c>, <c>taperedCurve</c>, <c>loftedPatch</c>,
/// <c>foliageCrown</c>, <c>eyeCluster</c>) into standard convex <c>.cvg.json</c> shapes.
/// </summary>
internal static class SketchPrimitives
{
    public static void ExpandArray(JsonArray? input, JsonArray output)
    {
        if (input is null)
        {
            return;
        }

        foreach (JsonNode? node in input)
        {
            if (node is not JsonObject obj)
            {
                continue;
            }

            string kind = obj["kind"]?.GetValue<string>() ?? string.Empty;
            switch (kind)
            {
                case "bevelPolygon":
                    ExpandBevelPolygon(obj, output);
                    break;

                case "taperedCurve":
                    ExpandTaperedCurve(obj, output);
                    break;

                case "loftedPatch":
                    ExpandLoftedPatch(obj, output);
                    break;

                case "foliageCrown":
                    ExpandFoliageCrown(obj, output);
                    break;

                case "eyeCluster":
                    ExpandEyeCluster(obj, output);
                    break;

                default:
                    output.Add(obj.DeepClone());
                    break;
            }
        }
    }

    private static void ExpandBevelPolygon(JsonObject obj, JsonArray output)
    {
        List<Vector2> pts = ReadPointList(obj["points"] as JsonArray);
        if (pts.Count < 3)
        {
            return;
        }

        string baseColor = Str(obj, "color", "#94A3B8");
        string? hiColor = OptStr(obj, "highlightColor");
        string? shColor = OptStr(obj, "shadowColor");
        string? rimColor = OptStr(obj, "rimColor");
        string? outlineColor = OptStr(obj, "outlineColor");
        float outlineThickness = Num(obj, "outlineThickness", 1.0f);
        float inset = Num(obj, "inset", 0.75f);
        Vector2 lightDir = Vector2.Normalize(new Vector2(Num(obj, "lightX", -0.707f), Num(obj, "lightY", -0.707f)));

        JsonObject basePoly = CreateBaseShape("polygon", obj);
        basePoly["points"] = ToPointsJson(pts);
        basePoly["color"] = baseColor;
        float polyShade = Num(obj, "shade", 1.0f);
        if (polyShade < 0.99f)
        {
            basePoly["shade"] = Math.Round(polyShade, 2);
        }

        if (outlineColor is not null)
        {
            basePoly["outlineColor"] = outlineColor;
            basePoly["outlineThickness"] = Math.Round(outlineThickness, 2);
        }

        output.Add(basePoly);

        float outerPad = outlineColor is not null ? MathF.Max(0.45f, outlineThickness * 0.55f) : 0.05f;
        List<Vector2> outer = SplineMath.InsetPolygon(pts, outerPad);
        List<Vector2> inner = SplineMath.InsetPolygon(pts, outerPad + MathF.Max(0.35f, inset));

        float area = 0f;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 a = pts[i];
            Vector2 b = pts[(i + 1) % pts.Count];
            area += (a.X * b.Y) - (b.X * a.Y);
        }

        float sign = area >= 0f ? 1f : -1f;
        int bestRimIdx = -1;
        float bestRimDot = float.MinValue;

        for (int i = 0; i < pts.Count; i++)
        {
            int next = (i + 1) % pts.Count;
            Vector2 edge = pts[next] - pts[i];
            if (edge.LengthSquared() < 0.20f)
            {
                continue;
            }

            if (Vector2.Dot(inner[next] - inner[i], outer[next] - outer[i]) <= 0.05f)
            {
                continue;
            }

            Vector2 unitEdge = Vector2.Normalize(edge);
            Vector2 outward = new Vector2(unitEdge.Y, -unitEdge.X) * sign;
            float dot = Vector2.Dot(outward, lightDir);

            if (dot > bestRimDot)
            {
                bestRimDot = dot;
                bestRimIdx = i;
            }

            if (hiColor is not null && dot >= 0.20f)
            {
                JsonObject hiQuad = CreateBaseShape("polygon", obj);
                hiQuad["points"] = ToPointsJson([outer[i], outer[next], inner[next], inner[i]]);
                hiQuad["color"] = hiColor;
                hiQuad["shade"] = 0.0;
                output.Add(hiQuad);
            }
            else if (shColor is not null && dot <= -0.20f)
            {
                JsonObject shQuad = CreateBaseShape("polygon", obj);
                shQuad["points"] = ToPointsJson([outer[i], outer[next], inner[next], inner[i]]);
                shQuad["color"] = shColor;
                shQuad["shade"] = 0.0;
                output.Add(shQuad);
            }
        }

        if (rimColor is not null && bestRimIdx >= 0)
        {
            int bestNext = (bestRimIdx + 1) % outer.Count;
            Vector2 a = outer[bestRimIdx];
            Vector2 b = outer[bestNext];
            JsonObject rim = CreateBaseShape("line", obj);
            rim["x"] = Math.Round(a.X, 2);
            rim["y"] = Math.Round(a.Y, 2);
            rim["x2"] = Math.Round(b.X, 2);
            rim["y2"] = Math.Round(b.Y, 2);
            rim["thickness"] = Math.Round(Num(obj, "rimThickness", 0.75f), 2);
            rim["color"] = rimColor;
            output.Add(rim);
        }
    }

    private static void ExpandTaperedCurve(JsonObject obj, JsonArray output)
    {
        List<Vector2> anchors = ReadPointList(obj["anchors"] as JsonArray);
        if (anchors.Count < 2)
        {
            return;
        }

        int segments = Math.Clamp((int)Num(obj, "segments", 8f), 2, 24);
        List<float> widths = ReadFloatList(obj["widths"] as JsonArray);
        if (widths.Count == 0)
        {
            widths = [Num(obj, "startWidth", 3f), Num(obj, "endWidth", 1f)];
        }

        List<Vector2> pts = SplineMath.SampleCurve(anchors, segments);
        List<Vector2> normals = SplineMath.ComputeNormals(pts);
        List<Vector2> left = new(pts.Count);
        List<Vector2> right = new(pts.Count);

        for (int i = 0; i < pts.Count; i++)
        {
            float t = (float)i / (pts.Count - 1);
            float halfW = MathF.Max(0.15f, SplineMath.EvaluateScalar(widths, t) * 0.5f);
            left.Add(pts[i] + (normals[i] * halfW));
            right.Add(pts[i] - (normals[i] * halfW));
        }

        string color = Str(obj, "color", "#CBD5E1");
        string? hiColor = OptStr(obj, "highlightColor");
        string? outlineColor = OptStr(obj, "outlineColor");
        float outlineThickness = Num(obj, "outlineThickness", 1.0f);
        float shade = Num(obj, "shade", 1.0f);

        for (int i = 0; i < pts.Count - 1; i++)
        {
            JsonObject quad = CreateBaseShape("polygon", obj);
            quad["points"] = ToPointsJson([left[i], left[i + 1], right[i + 1], right[i]]);
            quad["color"] = color;
            if (shade < 0.99f)
            {
                quad["shade"] = Math.Round(shade, 2);
            }

            output.Add(quad);

            if (hiColor is not null)
            {
                Vector2 m0 = Vector2.Lerp(left[i], right[i], 0.45f);
                Vector2 m1 = Vector2.Lerp(left[i + 1], right[i + 1], 0.45f);
                JsonObject hiQuad = CreateBaseShape("polygon", obj);
                hiQuad["points"] = ToPointsJson([left[i], left[i + 1], m1, m0]);
                hiQuad["color"] = hiColor;
                hiQuad["shade"] = 0.0;
                output.Add(hiQuad);
            }
        }

        if (outlineColor is not null)
        {
            for (int i = 0; i < pts.Count - 1; i++)
            {
                AddLine(output, obj, left[i], left[i + 1], outlineColor, outlineThickness);
                AddLine(output, obj, right[i], right[i + 1], outlineColor, outlineThickness);
            }

            if (Vector2.DistanceSquared(left[0], right[0]) > 0.1f)
            {
                AddLine(output, obj, left[0], right[0], outlineColor, outlineThickness);
            }

            if (Vector2.DistanceSquared(left[^1], right[^1]) > 0.1f)
            {
                AddLine(output, obj, left[^1], right[^1], outlineColor, outlineThickness);
            }
        }
    }

    private static void ExpandLoftedPatch(JsonObject obj, JsonArray output)
    {
        List<Vector2> topAnchors = ReadPointList(obj["topAnchors"] as JsonArray);
        List<Vector2> bottomAnchors = ReadPointList(obj["bottomAnchors"] as JsonArray);
        if (topAnchors.Count < 2 || bottomAnchors.Count < 2)
        {
            return;
        }

        int cols = Math.Clamp((int)Num(obj, "cols", 6f), 2, 16);
        int rows = Math.Clamp((int)Num(obj, "rows", 3f), 1, 8);
        List<Vector2> top = SplineMath.SampleCurve(topAnchors, cols);
        List<Vector2> bottom = SplineMath.SampleCurve(bottomAnchors, cols);

        List<string> rowColors = ReadStringList(obj["rowColors"] as JsonArray);
        string fallbackColor = Str(obj, "color", "#94A3B8");
        string? seamColor = OptStr(obj, "seamColor");
        float seamThickness = Num(obj, "seamThickness", 0.9f);
        string? outlineColor = OptStr(obj, "outlineColor");
        float outlineThickness = Num(obj, "outlineThickness", 1.0f);
        float shade = Num(obj, "shade", rowColors.Count > 1 ? 0f : 1.0f);

        Vector2[,] grid = new Vector2[rows + 1, cols + 1];
        for (int r = 0; r <= rows; r++)
        {
            float v = (float)r / rows;
            for (int c = 0; c <= cols; c++)
            {
                grid[r, c] = Vector2.Lerp(top[c], bottom[c], v);
            }
        }

        for (int r = 0; r < rows; r++)
        {
            string rowCol = rowColors.Count > 0 ? rowColors[Math.Min(r, rowColors.Count - 1)] : fallbackColor;
            for (int c = 0; c < cols; c++)
            {
                JsonObject quad = CreateBaseShape("polygon", obj);
                quad["points"] = ToPointsJson([grid[r, c], grid[r, c + 1], grid[r + 1, c + 1], grid[r + 1, c]]);
                quad["color"] = rowCol;
                if (shade < 0.99f)
                {
                    quad["shade"] = Math.Round(shade, 2);
                }

                output.Add(quad);
            }
        }

        if (seamColor is not null)
        {
            for (int r = 1; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    AddLine(output, obj, grid[r, c], grid[r, c + 1], seamColor, seamThickness);
                }
            }
        }

        if (outlineColor is not null)
        {
            for (int c = 0; c < cols; c++)
            {
                AddLine(output, obj, grid[0, c], grid[0, c + 1], outlineColor, outlineThickness);
                AddLine(output, obj, grid[rows, c], grid[rows, c + 1], outlineColor, outlineThickness);
            }

            for (int r = 0; r < rows; r++)
            {
                AddLine(output, obj, grid[r, 0], grid[r + 1, 0], outlineColor, outlineThickness);
                AddLine(output, obj, grid[r, cols], grid[r + 1, cols], outlineColor, outlineThickness);
            }
        }
    }

    private static void ExpandFoliageCrown(JsonObject obj, JsonArray output)
    {
        if (obj["lobes"] is not JsonArray lobes || lobes.Count == 0)
        {
            return;
        }

        string edgeColor = Str(obj, "edgeColor", "$leafEdge");
        string darkColor = Str(obj, "darkColor", "$leafDark");
        string midColor = Str(obj, "midColor", "$leafMid");
        string lightColor = Str(obj, "lightColor", "$leafLight");
        string? tipColor = OptStr(obj, "tipColor");
        float crownShade = Num(obj, "shade", 1.0f);
        int seed = (int)Num(obj, "seed", 17f);
        Random rng = new(seed);

        List<(float X, float Y, float Rx, float Ry)> lobeData = new(lobes.Count);
        foreach (JsonNode? n in lobes)
        {
            if (n is JsonObject l)
            {
                lobeData.Add((Num(l, "x", 0f), Num(l, "y", -18f), Num(l, "rx", 10f), Num(l, "ry", 8f)));
            }
        }

        float cx = 0f;
        float cy = 0f;
        foreach ((float lx, float ly, float _, float _) in lobeData)
        {
            cx += lx;
            cy += ly;
        }

        cx = Num(obj, "centerX", cx / lobeData.Count);
        cy = Num(obj, "centerY", cy / lobeData.Count);

        float spanRx = 1f;
        float spanRy = 1f;
        foreach ((float lx, float ly, float rx, float ry) in lobeData)
        {
            spanRx = MathF.Max(spanRx, MathF.Abs(lx - cx) + rx);
            spanRy = MathF.Max(spanRy, MathF.Abs(ly - cy) + ry);
        }

        int vines = (int)Num(obj, "vines", 0f);
        if (vines > 0)
        {
            string vineColor = Str(obj, "vineColor", darkColor);
            for (int i = 0; i < vines; i++)
            {
                (float lx, float ly, float rx, float ry) = lobeData[i % lobeData.Count];
                float vx = lx + (float)((rng.NextDouble() - 0.5) * rx * 0.9);
                float vy = ly + (ry * 0.35f);
                float len1 = 4.2f + (float)(rng.NextDouble() * 3.5);
                float len2 = 3.2f + (float)(rng.NextDouble() * 3.2);
                float sway = (float)((rng.NextDouble() - 0.5) * 1.6);
                Vector2 p0 = new(vx, vy);
                Vector2 p1 = new(vx + sway, vy + len1);
                Vector2 p2 = new(vx + (sway * 0.5f), vy + len1 + len2);

                JsonObject seg1 = CreateBaseShape("capsule", obj);
                seg1["x"] = Math.Round(p0.X, 2);
                seg1["y"] = Math.Round(p0.Y, 2);
                seg1["x2"] = Math.Round(p1.X, 2);
                seg1["y2"] = Math.Round(p1.Y, 2);
                seg1["thickness"] = 1.15;
                seg1["color"] = vineColor;
                seg1["shade"] = 0.0;
                output.Add(seg1);

                JsonObject seg2 = CreateBaseShape("capsule", obj);
                seg2["x"] = Math.Round(p1.X, 2);
                seg2["y"] = Math.Round(p1.Y, 2);
                seg2["x2"] = Math.Round(p2.X, 2);
                seg2["y2"] = Math.Round(p2.Y, 2);
                seg2["thickness"] = 0.85;
                seg2["color"] = vineColor;
                seg2["shade"] = 0.0;
                output.Add(seg2);
            }
        }

        // Layer 1: Unified outer dark-edge crown silhouette
        AddFoliagePuff(output, obj, cx, cy + 1.0f, spanRx * 0.72f, spanRy * 0.68f, edgeColor, crownShade);
        foreach ((float lx, float ly, float rx, float ry) in lobeData)
        {
            AddFoliagePuff(output, obj, lx, ly + 0.8f, rx * 1.05f, ry * 1.05f, edgeColor, crownShade);
        }

        // Layer 2: Deep foliage mass shifted inward/upward so dark outline only frames the outer rim
        AddFoliagePuff(output, obj, cx + 0.8f, cy + 0.8f, spanRx * 0.68f, spanRy * 0.64f, darkColor, crownShade);
        foreach ((float lx, float ly, float rx, float ry) in lobeData)
        {
            AddFoliagePuff(output, obj, lx + ((cx - lx) * 0.10f), ly - 0.7f, rx * 0.94f, ry * 0.90f, darkColor, crownShade);
        }

        // Layer 3: Cohesive unifying mid-tone canopy (no separate ball trenches)
        AddFoliagePuff(output, obj, cx - 1.0f, cy - 1.4f, spanRx * 0.66f, spanRy * 0.60f, midColor, crownShade);
        float maxBias = (spanRx + spanRy) * 0.28f;
        foreach ((float lx, float ly, float rx, float ry) in lobeData)
        {
            if (lx - cx + ly - cy <= maxBias)
            {
                AddFoliagePuff(output, obj, lx - (rx * 0.10f), ly - (ry * 0.14f), rx * 0.86f, ry * 0.82f, midColor, crownShade);
            }
        }

        // Layer 4: Sunlit upper-left clusters strictly on the top-left crown crest
        List<(float X, float Y, float Rx, float Ry)> sunlit = [.. lobeData];
        sunlit.Sort((a, b) =>
        {
            float sa = -(a.X - cx) - (1.35f * (a.Y - cy));
            float sb = -(b.X - cx) - (1.35f * (b.Y - cy));
            return sb.CompareTo(sa);
        });

        int lightCount = Math.Min(3, sunlit.Count);
        for (int i = 0; i < lightCount; i++)
        {
            (float lx, float ly, float rx, float ry) = sunlit[i];
            AddFoliagePuff(output, obj, lx - (rx * 0.18f), ly - (ry * 0.26f), rx * 0.54f, ry * 0.44f, lightColor, crownShade);
        }

        // Layer 5: Optional top-left leaf tip highlights & scattered sun-blossoms
        if (tipColor is not null)
        {
            int tipCount = Math.Min(2, sunlit.Count);
            for (int i = 0; i < tipCount; i++)
            {
                (float lx, float ly, float rx, float ry) = sunlit[i];
                AddFoliagePuff(output, obj, lx - (rx * 0.24f), ly - (ry * 0.34f), rx * 0.30f, ry * 0.24f, tipColor, crownShade);
            }
        }

        int blossoms = (int)Num(obj, "blossoms", 0f);
        if (blossoms > 0)
        {
            string blossomColor = Str(obj, "blossomColor", "#FEF08A");
            for (int i = 0; i < blossoms; i++)
            {
                (float lx, float ly, float rx, float ry) = lobeData[i * 3 % lobeData.Count];
                float bx = lx + (float)((rng.NextDouble() - 0.5) * rx * 0.9);
                float by = ly + (float)((rng.NextDouble() - 0.65) * ry * 0.8);
                AddFoliagePuff(output, obj, bx, by, 1.35f, 1.15f, blossomColor, 0.0f);
            }
        }
    }

    private static void ExpandEyeCluster(JsonObject obj, JsonArray output)
    {
        float x = Num(obj, "x", 0f);
        float y = Num(obj, "y", 0f);
        float rx = Num(obj, "rx", 2.4f);
        float ry = Num(obj, "ry", 2.2f);
        string socketColor = Str(obj, "socketColor", "#0F172A");
        string irisDark = Str(obj, "irisDark", "#B45309");
        string irisBright = Str(obj, "irisBright", "#FDE047");
        string pupilColor = Str(obj, "pupilColor", "#0B0B0B");

        AddEllipse(output, obj, x, y, rx * 1.18f, ry * 1.18f, socketColor, 0.0f);
        AddEllipse(output, obj, x, y, rx, ry, irisDark, 0.0f);
        AddEllipse(output, obj, x - (rx * 0.12f), y - (ry * 0.12f), rx * 0.72f, ry * 0.72f, irisBright, 0.0f);
        AddEllipse(output, obj, x + (rx * 0.08f), y, rx * 0.28f, ry * 0.58f, pupilColor, 0.0f);
        AddEllipse(output, obj, x - (rx * 0.34f), y - (ry * 0.34f), MathF.Max(0.45f, rx * 0.24f), MathF.Max(0.45f, ry * 0.24f), "#FFFFFF", 0.0f);
    }

    private static void AddFoliagePuff(
        JsonArray output, JsonObject template, float x, float y, float rx, float ry, string color, float shade = 1.0f) =>
        AddEllipse(output, template, x, y, rx, ry, color, shade);

    private static void AddEllipse(JsonArray output, JsonObject template, float x, float y, float rx, float ry, string color, float shade = 1.0f)
    {
        JsonObject e = CreateBaseShape("ellipse", template);
        e["x"] = Math.Round(x, 2);
        e["y"] = Math.Round(y, 2);
        e["rx"] = Math.Round(MathF.Max(0.25f, rx), 2);
        e["ry"] = Math.Round(MathF.Max(0.25f, ry), 2);
        e["color"] = color;
        if (shade < 0.99f)
        {
            e["shade"] = Math.Round(shade, 2);
        }

        output.Add(e);
    }

    private static void AddLine(JsonArray output, JsonObject template, Vector2 a, Vector2 b, string color, float thickness)
    {
        JsonObject l = CreateBaseShape("line", template);
        l["x"] = Math.Round(a.X, 2);
        l["y"] = Math.Round(a.Y, 2);
        l["x2"] = Math.Round(b.X, 2);
        l["y2"] = Math.Round(b.Y, 2);
        l["thickness"] = Math.Round(thickness, 2);
        l["color"] = color;
        output.Add(l);
    }

    private static JsonObject CreateBaseShape(string kind, JsonObject template)
    {
        JsonObject s = new() { ["kind"] = kind };
        if (template["bone"] is JsonNode bone)
        {
            s["bone"] = bone.DeepClone();
        }

        if (template["facing"] is JsonNode facing)
        {
            s["facing"] = facing.DeepClone();
        }

        if (template["tag"] is JsonNode tag)
        {
            s["tag"] = tag.DeepClone();
        }

        if (template["role"] is JsonNode role)
        {
            s["role"] = role.DeepClone();
        }

        return s;
    }

    private static List<Vector2> ReadPointList(JsonArray? arr)
    {
        List<Vector2> list = [];
        if (arr is null)
        {
            return list;
        }

        foreach (JsonNode? n in arr)
        {
            if (n is JsonArray pair && pair.Count >= 2)
            {
                list.Add(new Vector2((float)pair[0]!.GetValue<double>(), (float)pair[1]!.GetValue<double>()));
            }
        }

        return list;
    }

    private static List<float> ReadFloatList(JsonArray? arr)
    {
        List<float> list = [];
        if (arr is null)
        {
            return list;
        }

        foreach (JsonNode? n in arr)
        {
            if (n is JsonValue v && v.TryGetValue(out double d))
            {
                list.Add((float)d);
            }
        }

        return list;
    }

    private static List<string> ReadStringList(JsonArray? arr)
    {
        List<string> list = [];
        if (arr is null)
        {
            return list;
        }

        foreach (JsonNode? n in arr)
        {
            if (n is JsonValue v && v.TryGetValue(out string? s) && s is not null)
            {
                list.Add(s);
            }
        }

        return list;
    }

    private static JsonArray ToPointsJson(IReadOnlyList<Vector2> pts)
    {
        JsonArray arr = [];
        for (int i = 0; i < pts.Count; i++)
        {
            arr.Add(new JsonArray(Math.Round(pts[i].X, 2), Math.Round(pts[i].Y, 2)));
        }

        return arr;
    }

    private static string Str(JsonObject obj, string key, string fallback) =>
        obj[key] is JsonValue v && v.TryGetValue(out string? s) && !string.IsNullOrEmpty(s) ? s : fallback;

    private static string? OptStr(JsonObject obj, string key) =>
        obj[key] is JsonValue v && v.TryGetValue(out string? s) && !string.IsNullOrEmpty(s) ? s : null;

    private static float Num(JsonObject obj, string key, float fallback) =>
        obj[key] is JsonValue v && v.TryGetValue(out double d) ? (float)d : fallback;
}
