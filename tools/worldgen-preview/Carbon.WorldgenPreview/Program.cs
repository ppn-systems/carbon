// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;

namespace Carbon.WorldgenPreview;

/// <summary>
/// Renders a macro view of the procedural overworld to a PNG (one pixel per <c>stride</c> tiles, shaded by biome and
/// height level, points of interest marked) and prints biome area shares and point-of-interest counts.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length < 1)
        {
            Console.Error.WriteLine("usage: Carbon.WorldgenPreview <seed> [halfTiles=6144] [stride=12] [out.png]");
            return 2;
        }

        ulong seed = ulong.Parse(args[0], CultureInfo.InvariantCulture);
        int half = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 6144;
        int stride = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 12;
        string output = args.Length > 3 ? args[3] : $"worldgen_seed{seed}.png";

        ProceduralWorldGenerator generator = new(seed);
        int size = 2 * half / stride;
        byte[] rgb = new byte[size * size * 3];
        Dictionary<BiomeType, int> biomes = [];
        for (int py = 0; py < size; py++)
        {
            for (int px = 0; px < size; px++)
            {
                MapTile tile = generator.SampleTile(-half + (px * stride), -half + (py * stride));
                biomes[tile.Biome] = biomes.GetValueOrDefault(tile.Biome) + 1;
                (byte r, byte g, byte b) = BiomeColor(tile.Biome);
                float shade = 0.85f + (0.1f * tile.HeightLevel);
                int o = ((py * size) + px) * 3;
                rgb[o] = (byte)Math.Min(255, (int)(r * shade));
                rgb[o + 1] = (byte)Math.Min(255, (int)(g * shade));
                rgb[o + 2] = (byte)Math.Min(255, (int)(b * shade));
            }
        }

        Dictionary<PointOfInterestType, int> pois = [];
        int sites = (half / PointOfInterestResolver.SiteSize) + 1;
        for (int sy = -sites; sy < sites; sy++)
        {
            for (int sx = -sites; sx < sites; sx++)
            {
                PointOfInterest poi = generator.Landmarks.GetSite(sx, sy);
                if (poi.Type == PointOfInterestType.None)
                {
                    continue;
                }

                pois[poi.Type] = pois.GetValueOrDefault(poi.Type) + 1;
                Mark(rgb, size, (poi.TileX + half) / stride, (poi.TileY + half) / stride, PoiColor(poi.Type));
            }
        }

        PngWriter.WriteRgb(output, size, size, rgb);
        long total = (long)size * size;
        Console.WriteLine($"seed {seed}, {2 * half} x {2 * half} tiles, stride {stride}, spawn {generator.SpawnTile}");
        foreach (KeyValuePair<BiomeType, int> kv in Sorted(biomes))
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {kv.Key,-16} {100.0 * kv.Value / total,5:F1} %"));
        }

        foreach (KeyValuePair<PointOfInterestType, int> kv in pois)
        {
            Console.WriteLine($"  POI {kv.Key,-16} {kv.Value}");
        }

        Console.WriteLine($"wrote {output}");
        return 0;
    }

    private static List<KeyValuePair<BiomeType, int>> Sorted(Dictionary<BiomeType, int> counts)
    {
        List<KeyValuePair<BiomeType, int>> list = [.. counts];
        list.Sort((a, b) => b.Value.CompareTo(a.Value));
        return list;
    }

    private static void Mark(byte[] rgb, int size, int cx, int cy, (byte R, byte G, byte B) color)
    {
        for (int dy = -3; dy <= 3; dy++)
        {
            for (int dx = -3; dx <= 3; dx++)
            {
                int x = cx + dx;
                int y = cy + dy;
                if ((uint)x >= (uint)size || (uint)y >= (uint)size)
                {
                    continue;
                }

                bool border = Math.Abs(dx) == 3 || Math.Abs(dy) == 3;
                int o = ((y * size) + x) * 3;
                rgb[o] = border ? (byte)0 : color.R;
                rgb[o + 1] = border ? (byte)0 : color.G;
                rgb[o + 2] = border ? (byte)0 : color.B;
            }
        }
    }

    private static (byte R, byte G, byte B) PoiColor(PointOfInterestType type) => type switch
    {
        PointOfInterestType.RiverVillage => (255, 220, 0),
        PointOfInterestType.SnowVillage => (255, 60, 200),
        PointOfInterestType.DesertVillage => (255, 120, 0),
        PointOfInterestType.SwampVillage => (120, 255, 120),
        PointOfInterestType.MountainShrine => (255, 0, 0),
        PointOfInterestType.None => (255, 255, 255),
        _ => (255, 255, 255),
    };

    private static (byte R, byte G, byte B) BiomeColor(BiomeType biome) => biome switch
    {
        BiomeType.DeepOcean => (22, 58, 110),
        BiomeType.ShallowWater => (46, 125, 192),
        BiomeType.BeachSand => (234, 217, 164),
        BiomeType.AncientForest => (42, 107, 56),
        BiomeType.MistySwamp => (86, 105, 74),
        BiomeType.DuneDesert => (221, 174, 94),
        BiomeType.Savanna => (185, 169, 86),
        BiomeType.RedMesa => (180, 90, 56),
        BiomeType.TropicalJungle => (30, 140, 90),
        BiomeType.FrozenTundra => (211, 225, 236),
        BiomeType.AlpinePeaks => (154, 163, 174),
        BiomeType.VolcanicAshland => (78, 66, 68),
        BiomeType.BlossomWoods => (180, 139, 164),
        BiomeType.SkyAbyss => (59, 130, 246),
        BiomeType.LushPlains => (95, 160, 78),
        _ => (95, 160, 78),
    };
}
