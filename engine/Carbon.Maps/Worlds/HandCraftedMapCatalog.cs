// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;

namespace Carbon.Maps.Worlds;

/// <summary>
/// Parses hand-crafted tilemap JSON documents (e.g. <c>resources/maps/skyhaven.json</c>) into
/// <see cref="HandCraftedMapTemplate"/> instances (ADR-050).
/// </summary>
public static class HandCraftedMapCatalog
{
    private const string SkyhavenResourceName = "Carbon.Maps.Worlds.skyhaven.json";

    private static readonly Lazy<HandCraftedMapTemplate> s_skyhaven = new(LoadSkyhavenEmbedded);

    /// <summary>Gets the shipped hand-crafted Skyhaven citadel map.</summary>
    public static HandCraftedMapTemplate Skyhaven => s_skyhaven.Value;

    /// <summary>Loads the embedded <c>skyhaven.json</c> shipped with <c>Carbon.Maps</c>.</summary>
    public static HandCraftedMapTemplate LoadSkyhavenEmbedded()
    {
        Assembly asm = typeof(HandCraftedMapCatalog).Assembly;
        using Stream stream = asm.GetManifestResourceStream(SkyhavenResourceName)
            ?? throw new InvalidOperationException($"Embedded hand-crafted map '{SkyhavenResourceName}' was not found.");
        return Parse(stream);
    }

    /// <summary>Parses a hand-crafted map JSON stream.</summary>
    public static HandCraftedMapTemplate Parse(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using JsonDocument doc = JsonDocument.Parse(stream);
        JsonElement root = doc.RootElement;

        string mapId = root.GetProperty("mapId").GetString() ?? "skyhaven";
        int originX = root.GetProperty("originX").GetInt32();
        int originY = root.GetProperty("originY").GetInt32();
        int width = root.GetProperty("width").GetInt32();
        int height = root.GetProperty("height").GetInt32();
        if (width <= 0 || height <= 0)
        {
            throw new InvalidDataException($"Hand-crafted map '{mapId}' must have positive dimensions (got {width}x{height}).");
        }

        (int X, int Y) spawnTile = ReadCoordPair(root.GetProperty("spawnTile"));
        (int X, int Y) dockTile = ReadCoordPair(root.GetProperty("balloonDockTile"));

        Dictionary<char, (BiomeKind Biome, byte Height, bool IsSolid)> terrainLegend = ParseTerrainLegend(root.GetProperty("terrainLegend"));
        Dictionary<char, StructureKind> structureLegend = ParseStructureLegend(root.GetProperty("structureLegend"));
        Dictionary<char, (MapPropKind Type, float Scale)> propLegend = ParsePropLegend(root.GetProperty("propLegend"));

        MapTile[] tiles = ParseTerrainTiles(root.GetProperty("terrainRows"), originX, originY, width, height, terrainLegend);
        List<HandCraftedStructurePlacement> structures = ParseStructures(root, originX, originY, width, height, structureLegend);
        Dictionary<long, List<HandCraftedPropPlacement>> propsByChunk = ParsePropsByChunk(root, originX, originY, width, height, propLegend);
        List<HandCraftedNpcPlacement> npcs = ParseNpcs(root);

        return new HandCraftedMapTemplate(mapId, originX, originY, width, height, spawnTile, dockTile, tiles, structures, propsByChunk, npcs)
        {
            GuildVaultTile = root.TryGetProperty("guildVaultTile", out JsonElement vault) ? ReadCoordPair(vault) : null,
        };
    }

    private static (int X, int Y) ReadCoordPair(JsonElement pair) => (pair[0].GetInt32(), pair[1].GetInt32());

    private static MapTile[] ParseTerrainTiles(
        JsonElement terrainRows,
        int originX,
        int originY,
        int width,
        int height,
        Dictionary<char, (BiomeKind Biome, byte Height, bool IsSolid)> terrainLegend)
    {
        MapTile[] tiles = new MapTile[width * height];
        int rowCount = Math.Min(height, terrainRows.GetArrayLength());
        for (int y = 0; y < height; y++)
        {
            string row = y < rowCount ? (terrainRows[y].GetString() ?? string.Empty) : string.Empty;
            int wy = originY + y;
            for (int x = 0; x < width; x++)
            {
                char ch = x < row.Length ? row[x] : '.';
                (BiomeKind biome, byte h, bool isSolid) = terrainLegend.TryGetValue(ch, out (BiomeKind Biome, byte Height, bool IsSolid) entry)
                    ? entry
                    : (BiomeKind.SkyAbyss, (byte)0, true);
                byte variant = HandCraftedMapTemplate.ComputeTileVariant(originX + x, wy);
                tiles[(y * width) + x] = new MapTile(biome, h * 0.25f, 0.55f, 0.55f, isSolid, variant, h);
            }
        }

        return tiles;
    }

    private static List<HandCraftedStructurePlacement> ParseStructures(
        JsonElement root,
        int originX,
        int originY,
        int width,
        int height,
        Dictionary<char, StructureKind> structureLegend)
    {
        List<HandCraftedStructurePlacement> structures = [];
        StructureKind[,] floorGrid = new StructureKind[height, width];

        if (root.TryGetProperty("floorRows", out JsonElement floorRows))
        {
            ForEachRowSymbol(floorRows, width, height, (x, y, ch) =>
            {
                if (structureLegend.TryGetValue(ch, out StructureKind floorType) && floorType != StructureKind.None)
                {
                    floorGrid[y, x] = floorType;
                    structures.Add(new HandCraftedStructurePlacement(originX + x, originY + y, floorType, StructureKind.None));
                }
            });
        }

        if (root.TryGetProperty("structureRows", out JsonElement structureRows))
        {
            ForEachRowSymbol(structureRows, width, height, (x, y, ch) =>
            {
                if (structureLegend.TryGetValue(ch, out StructureKind stType) && stType != StructureKind.None)
                {
                    structures.Add(new HandCraftedStructurePlacement(originX + x, originY + y, stType, floorGrid[y, x]));
                }
            });
        }

        return structures;
    }

    private static Dictionary<long, List<HandCraftedPropPlacement>> ParsePropsByChunk(
        JsonElement root,
        int originX,
        int originY,
        int width,
        int height,
        Dictionary<char, (MapPropKind Type, float Scale)> propLegend)
    {
        Dictionary<long, List<HandCraftedPropPlacement>> propsByChunk = [];
        if (!root.TryGetProperty("propRows", out JsonElement propRows))
        {
            return propsByChunk;
        }

        ForEachRowSymbol(propRows, width, height, (x, y, ch) =>
        {
            if (!propLegend.TryGetValue(ch, out (MapPropKind Type, float Scale) prop) || prop.Type == MapPropKind.None)
            {
                return;
            }

            int wx = originX + x;
            int wy = originY + y;
            long chunkKey = Chunk2D.PackKey(Chunk2D.ToChunkCoord(wx), Chunk2D.ToChunkCoord(wy));
            if (!propsByChunk.TryGetValue(chunkKey, out List<HandCraftedPropPlacement>? list))
            {
                list = [];
                propsByChunk[chunkKey] = list;
            }

            list.Add(new HandCraftedPropPlacement(wx, wy, prop.Type, prop.Scale));
        });

        return propsByChunk;
    }

    private static void ForEachRowSymbol(JsonElement rows, int width, int height, Action<int, int, char> visitor)
    {
        int rowCount = Math.Min(height, rows.GetArrayLength());
        for (int y = 0; y < rowCount; y++)
        {
            string row = rows[y].GetString() ?? string.Empty;
            int colCount = Math.Min(width, row.Length);
            for (int x = 0; x < colCount; x++)
            {
                char ch = row[x];
                if (ch != '.')
                {
                    visitor(x, y, ch);
                }
            }
        }
    }

    private static List<HandCraftedNpcPlacement> ParseNpcs(JsonElement root)
    {
        List<HandCraftedNpcPlacement> npcs = [];
        if (!root.TryGetProperty("npcs", out JsonElement npcsEl))
        {
            return npcs;
        }

        foreach (JsonElement npc in npcsEl.EnumerateArray())
        {
            ushort archetypeId = npc.GetProperty("archetypeId").GetUInt16();
            string? profile = npc.TryGetProperty("traderProfileId", out JsonElement profEl) && profEl.ValueKind == JsonValueKind.String
                ? profEl.GetString()
                : null;
            byte roleIndex = npc.TryGetProperty("roleIndex", out JsonElement roleEl) ? roleEl.GetByte() : (byte)0;
            int tx = npc.GetProperty("tileX").GetInt32();
            int ty = npc.GetProperty("tileY").GetInt32();
            npcs.Add(new HandCraftedNpcPlacement(archetypeId, profile, roleIndex, tx, ty));
        }

        return npcs;
    }

    private static Dictionary<char, (BiomeKind Biome, byte Height, bool IsSolid)> ParseTerrainLegend(JsonElement legendEl)
    {
        Dictionary<char, (BiomeKind, byte, bool)> map = [];
        foreach (JsonProperty prop in legendEl.EnumerateObject())
        {
            if (prop.Name.Length == 0)
            {
                continue;
            }

            string biomeName = prop.Value.GetProperty("biome").GetString()
                ?? throw new InvalidDataException($"Terrain legend '{prop.Name}' is missing 'biome'.");
            BiomeKind biome = Enum.Parse<BiomeKind>(biomeName, ignoreCase: true);
            byte height = prop.Value.TryGetProperty("height", out JsonElement hEl) ? hEl.GetByte() : (byte)2;
            bool isSolid = prop.Value.TryGetProperty("solid", out JsonElement sEl) && sEl.GetBoolean();
            map[prop.Name[0]] = (biome, height, isSolid);
        }

        return map;
    }

    private static Dictionary<char, StructureKind> ParseStructureLegend(JsonElement legendEl)
    {
        Dictionary<char, StructureKind> map = [];
        foreach (JsonProperty prop in legendEl.EnumerateObject())
        {
            if (prop.Name.Length == 0)
            {
                continue;
            }

            string typeName = prop.Value.GetString()
                ?? throw new InvalidDataException($"Structure legend '{prop.Name}' is null.");
            map[prop.Name[0]] = Enum.Parse<StructureKind>(typeName, ignoreCase: true);
        }

        return map;
    }

    private static Dictionary<char, (MapPropKind Type, float Scale)> ParsePropLegend(JsonElement legendEl)
    {
        Dictionary<char, (MapPropKind, float)> map = [];
        foreach (JsonProperty prop in legendEl.EnumerateObject())
        {
            if (prop.Name.Length == 0)
            {
                continue;
            }

            string typeName = prop.Value.GetProperty("type").GetString()
                ?? throw new InvalidDataException($"Prop legend '{prop.Name}' is missing 'type'.");
            MapPropKind type = Enum.Parse<MapPropKind>(typeName, ignoreCase: true);
            float scale = prop.Value.TryGetProperty("scale", out JsonElement scEl) ? scEl.GetSingle() : 1.0f;
            map[prop.Name[0]] = (type, scale);
        }

        return map;
    }
}
