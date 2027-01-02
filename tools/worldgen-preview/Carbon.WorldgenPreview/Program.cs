// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;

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
        Dictionary<BiomeKind, int> biomes = [];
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

        Dictionary<PointOfInterestKind, int> pois = [];
        int sites = (half / PointOfInterestResolver.SiteSize) + 1;
        for (int sy = -sites; sy < sites; sy++)
        {
            for (int sx = -sites; sx < sites; sx++)
            {
                PointOfInterest poi = generator.Landmarks.GetSite(sx, sy);
                if (poi.Type == PointOfInterestKind.None)
                {
                    continue;
                }

                pois[poi.Type] = pois.GetValueOrDefault(poi.Type) + 1;
                Mark(rgb, size, (poi.TileX + half) / stride, (poi.TileY + half) / stride, PoiColor(poi.Type));
            }
        }

        Dictionary<PlaceKind, int> places = [];
        foreach (PlaceSites kind in generator.Places)
        {
            int cells = (half / kind.Grid.CellTiles) + 1;
            for (int cy = -cells; cy < cells; cy++)
            {
                for (int cx = -cells; cx < cells; cx++)
                {
                    PlaceSite site = kind.GetCell(cx, cy);
                    if (site.Exists && Math.Abs(site.TileX) < half && Math.Abs(site.TileY) < half)
                    {
                        places[kind.Kind] = places.GetValueOrDefault(kind.Kind) + 1;
                        Mark(rgb, size, (site.TileX + half) / stride, (site.TileY + half) / stride, PlaceColor(kind.Kind));
                    }
                }
            }
        }

        PngWriter.WriteRgb(output, size, size, rgb);
        long total = (long)size * size;
        Console.WriteLine($"seed {seed}, {2 * half} x {2 * half} tiles, stride {stride}, spawn {generator.SpawnTile}");
        foreach (KeyValuePair<BiomeKind, int> kv in Sorted(biomes))
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {kv.Key,-16} {100.0 * kv.Value / total,5:F1} %"));
        }

        foreach (KeyValuePair<PointOfInterestKind, int> kv in pois)
        {
            Console.WriteLine($"  POI {kv.Key,-16} {kv.Value}");
        }

        foreach (KeyValuePair<PlaceKind, int> kv in places)
        {
            Console.WriteLine($"  place {kv.Key,-14} {kv.Value}");
        }

        Console.WriteLine($"wrote {output}");
        return 0;
    }

    private static List<KeyValuePair<BiomeKind, int>> Sorted(Dictionary<BiomeKind, int> counts)
    {
        List<KeyValuePair<BiomeKind, int>> list = [.. counts];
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

    private static (byte R, byte G, byte B) PoiColor(PointOfInterestKind type) => type switch
    {
        PointOfInterestKind.RiverVillage => (255, 220, 0),
        PointOfInterestKind.SnowVillage => (255, 60, 200),
        PointOfInterestKind.DesertVillage => (255, 120, 0),
        PointOfInterestKind.SwampVillage => (120, 255, 120),
        PointOfInterestKind.MountainShrine => (255, 0, 0),
        PointOfInterestKind.None => (255, 255, 255),
        _ => (255, 255, 255),
    };

    private static (byte R, byte G, byte B) PlaceColor(PlaceKind kind) => kind switch
    {
        PlaceKind.Inn => (150, 90, 255),
        PlaceKind.Lighthouse => (255, 255, 255),
        PlaceKind.HotSpring => (0, 230, 230),
        PlaceKind.Shipwreck => (255, 140, 60),
        PlaceKind.SunkenTemple => (90, 255, 210),
        PlaceKind.LeftHome => (255, 210, 120),
        PlaceKind.MinersCamp => (255, 110, 110),
        PlaceKind.RootTemple => (255, 60, 200),
        PlaceKind.GreatTemple => (255, 0, 120),
        _ => (128, 128, 128),
    };

    private static (byte R, byte G, byte B) BiomeColor(BiomeKind biome) => biome switch
    {
        BiomeKind.DeepOcean => (22, 58, 110),
        BiomeKind.ShallowWater => (46, 125, 192),
        BiomeKind.BeachSand => (234, 217, 164),
        BiomeKind.AncientForest => (42, 107, 56),
        BiomeKind.MistySwamp => (86, 105, 74),
        BiomeKind.DuneDesert => (221, 174, 94),
        BiomeKind.Savanna => (185, 169, 86),
        BiomeKind.RedMesa => (180, 90, 56),
        BiomeKind.TropicalJungle => (30, 140, 90),
        BiomeKind.FrozenTundra => (211, 225, 236),
        BiomeKind.AlpinePeaks => (154, 163, 174),
        BiomeKind.VolcanicAshland => (78, 66, 68),
        BiomeKind.BlossomWoods => (180, 139, 164),
        BiomeKind.SkyAbyss => (59, 130, 246),
        BiomeKind.Cavern => (54, 48, 58),
        BiomeKind.LushPlains => (95, 160, 78),
        BiomeKind.GlowcapForest => (47, 122, 116),
        BiomeKind.SunlessShore => (143, 141, 126),
        BiomeKind.CrystalForest => (122, 92, 190),
        BiomeKind.SeaOfFire => (150, 48, 24),
        _ => (95, 160, 78),
    };
}
