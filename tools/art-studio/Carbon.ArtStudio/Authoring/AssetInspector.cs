// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Nodes;
using Carbon.ArtStudio.Catalog;
using Carbon.Desktop.VectorArt;

namespace Carbon.ArtStudio.Authoring;

/// <summary>Prints a concise technical breakdown of any <c>.cvg.json</c> asset and its real C# compilation result.</summary>
internal static class AssetInspector
{
    public static void PrintSummary(CompiledTarget target)
    {
        Console.WriteLine($"=== {target.Id} ({target.DisplayName}) ===");
        Console.WriteLine($"Path:     {target.SourcePath}");
        Console.WriteLine($"Category: {target.Category}");

        if (target.Item is { } item)
        {
            (float minX, float minY, float maxX, float maxY) = MeasureShapes(item.Shapes);
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"Item:     shapes={item.Shapes.Length}, grip=({item.GripPoint.X:F2},{item.GripPoint.Y:F2}), " +
                $"bounds=[{minX:F2}..{maxX:F2}] x [{minY:F2}..{maxY:F2}], worldScale={item.WorldScale:F2}"));
            PrintShapeSummary(item.Shapes);
        }

        if (target.Rig is { } rig)
        {
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"Rig:      shapes={rig.Shapes.Length}, designH={rig.DesignHeight:F1}, " +
                $"worldH={rig.WorldHeight:F1}, arrival={rig.Arrival?.ToString() ?? "none"}, modular={rig.SupportsModularHuman}"));
            PrintFacingCounts(rig.Shapes);
            if (target.RawJson["animations"] is JsonObject anims)
            {
                Console.WriteLine($"Clips:    {string.Join(", ", GetKeys(anims))}");
            }
        }

        if (target.Ride is { } ride)
        {
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"Ride:     drive={ride.Drive}, behind={ride.Behind.Shapes.Length}, front={ride.Front.Shapes.Length}, " +
                $"seatSouth=({ride.SeatSouth.X:F1},{ride.SeatSouth.Y:F1}), seatSide=({ride.SeatSide.X:F1},{ride.SeatSide.Y:F1})"));
        }

        if (target.Prop is { } prop)
        {
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"Prop:     designR={prop.DesignRadius:F1}, hasCanopy={prop.HasCanopy}, woody={prop.IsWoody}, " +
                $"bodies={prop.GroundBodies.Length}, canopies={prop.CanopyCrowns.Length}, remnants={prop.RemnantVariants.Length}"));
            if (prop.GroundBodies.Length > 0 && prop.GroundBodies[0].Length > 0)
            {
                PrintShapeSummary(prop.GroundBodies[0][0]);
            }
        }

        if (target.Structure is { } structure)
        {
            Console.WriteLine(
                $"Struct:   shapes={structure.Shapes.Length}, footprint={structure.FootprintWidth}x{structure.FootprintHeight}, " +
                $"hasFacings={structure.HasFacings}, openShapes={structure.OpenShapes.Length}");
            PrintShapeSummary(structure.Shapes);
        }

        if (target.Biome is { } biome)
        {
            Console.WriteLine(
                $"Biome:    ground=#{biome.GroundColor.R:X2}{biome.GroundColor.G:X2}{biome.GroundColor.B:X2}, " +
                $"detailVariants={biome.DetailVariants.Length}, detailChance={biome.DetailChancePercent}%");
        }

        if (target.RawJson["palette"] is JsonObject palette && palette.Count > 0)
        {
            Console.WriteLine("Palette:");
            foreach (KeyValuePair<string, JsonNode?> kv in palette)
            {
                string val = kv.Value?.GetValue<string>() ?? string.Empty;
                Console.WriteLine($"  ${kv.Key,-14} = {val}");
            }
        }
    }

    private static void PrintFacingCounts(CompiledVectorShape[] shapes)
    {
        int south = 0;
        int side = 0;
        int north = 0;
        int any = 0;
        foreach (ref readonly CompiledVectorShape s in shapes.AsSpan())
        {
            if (s.Facing == Desktop.VectorArt.Rendering.VectorFacingFilter.South)
            {
                south++;
            }
            else if (s.Facing == Desktop.VectorArt.Rendering.VectorFacingFilter.Side)
            {
                side++;
            }
            else if (s.Facing == Desktop.VectorArt.Rendering.VectorFacingFilter.North)
            {
                north++;
            }
            else
            {
                any++;
            }
        }

        Console.WriteLine($"Facings:  south={south}, side={side}, north={north}, any={any}");
    }

    private static void PrintShapeSummary(CompiledVectorShape[] shapes)
    {
        int outlined = 0;
        HashSet<string> outlines = new(StringComparer.Ordinal);
        foreach (ref readonly CompiledVectorShape s in shapes.AsSpan())
        {
            if (s.HasOutline)
            {
                outlined++;
                _ = outlines.Add($"#{s.OutlineColor.R:X2}{s.OutlineColor.G:X2}{s.OutlineColor.B:X2}");
            }
        }

        Console.WriteLine($"Outlines: {outlined}/{shapes.Length} outlined ({string.Join(", ", outlines)})");
    }

    private static (float MinX, float MinY, float MaxX, float MaxY) MeasureShapes(CompiledVectorShape[] shapes)
    {
        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;

        foreach (ref readonly CompiledVectorShape s in shapes.AsSpan())
        {
            if (s.PolygonPoints is { } pts)
            {
                foreach (System.Numerics.Vector2 p in pts)
                {
                    minX = MathF.Min(minX, p.X);
                    minY = MathF.Min(minY, p.Y);
                    maxX = MathF.Max(maxX, p.X);
                    maxY = MathF.Max(maxY, p.Y);
                }
            }
            else if (s.Kind is VectorShapeKind.Capsule or VectorShapeKind.Line)
            {
                minX = MathF.Min(minX, MathF.Min(s.P0.X, s.P1.X));
                minY = MathF.Min(minY, MathF.Min(s.P0.Y, s.P1.Y));
                maxX = MathF.Max(maxX, MathF.Max(s.P0.X, s.P1.X));
                maxY = MathF.Max(maxY, MathF.Max(s.P0.Y, s.P1.Y));
            }
            else
            {
                float hw = s.Kind == VectorShapeKind.Rect ? s.P1.X : s.P1.X;
                float hh = s.Kind == VectorShapeKind.Rect ? s.P1.Y : s.P1.Y;
                float cx = s.Kind == VectorShapeKind.Rect ? s.P0.X + (hw * 0.5f) : s.P0.X;
                float cy = s.Kind == VectorShapeKind.Rect ? s.P0.Y + (hh * 0.5f) : s.P0.Y;
                float rx = s.Kind == VectorShapeKind.Rect ? hw * 0.5f : hw;
                float ry = s.Kind == VectorShapeKind.Rect ? hh * 0.5f : hh;
                minX = MathF.Min(minX, cx - rx);
                minY = MathF.Min(minY, cy - ry);
                maxX = MathF.Max(maxX, cx + rx);
                maxY = MathF.Max(maxY, cy + ry);
            }
        }

        return minX > maxX ? (0f, 0f, 0f, 0f) : (minX, minY, maxX, maxY);
    }

    private static List<string> GetKeys(JsonObject obj)
    {
        List<string> keys = new(obj.Count);
        foreach (KeyValuePair<string, JsonNode?> kv in obj)
        {
            keys.Add(kv.Key);
        }

        return keys;
    }
}
