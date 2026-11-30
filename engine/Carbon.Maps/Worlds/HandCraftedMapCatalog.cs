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

        JsonElement spawnEl = root.GetProperty("spawnTile");
        (int X, int Y) spawnTile = (spawnEl[0].GetInt32(), spawnEl[1].GetInt32());

        JsonElement dockEl = root.GetProperty("balloonDockTile");
        (int X, int Y) dockTile = (dockEl[0].GetInt32(), dockEl[1].GetInt32());

        Dictionary<char, (BiomeType Biome, byte Height, bool IsSolid)> terrainLegend = ParseTerrainLegend(root.GetProperty("terrainLegend"));
        Dictionary<char, StructureType> structureLegend = ParseStructureLegend(root.GetProperty("structureLegend"));
        Dictionary<char, (MapPropType Type, float Scale)> propLegend = ParsePropLegend(root.GetProperty("propLegend"));

        MapTile[] tiles = new MapTile[width * height];
        JsonElement terrainRows = root.GetProperty("terrainRows");
        for (int y = 0; y < height; y++)
        {
            string row = terrainRows[y].GetString() ?? string.Empty;
            int wy = originY + y;
            for (int x = 0; x < width; x++)
            {
                char ch = x < row.Length ? row[x] : '.';
                (BiomeType biome, byte h, bool isSolid) = terrainLegend.TryGetValue(ch, out (BiomeType Biome, byte Height, bool IsSolid) entry)
                    ? entry
                    : (BiomeType.SkyAbyss, (byte)0, true);
                int wx = originX + x;
                byte variant = (byte)(((uint)(wx * 73856093) ^ (uint)(wy * 19349663)) & 0xFF);
                tiles[(y * width) + x] = new MapTile(biome, h * 0.25f, 0.55f, 0.55f, isSolid, variant, h);
            }
        }

        // Layered floors first, then walls/furniture/structures with FloorBeneath preserved.
        List<HandCraftedStructurePlacement> structures = [];
        StructureType[,] floorGrid = new StructureType[height, width];

        if (root.TryGetProperty("floorRows", out JsonElement floorRows))
        {
            for (int y = 0; y < height; y++)
            {
                string row = floorRows[y].GetString() ?? string.Empty;
                int wy = originY + y;
                for (int x = 0; x < width; x++)
                {
                    char ch = x < row.Length ? row[x] : '.';
                    if (ch == '.' || !structureLegend.TryGetValue(ch, out StructureType floorType) || floorType == StructureType.None)
                    {
                        continue;
                    }

                    floorGrid[y, x] = floorType;
                    structures.Add(new HandCraftedStructurePlacement(originX + x, wy, floorType, StructureType.None));
                }
            }
        }

        if (root.TryGetProperty("structureRows", out JsonElement structureRows))
        {
            for (int y = 0; y < height; y++)
            {
                string row = structureRows[y].GetString() ?? string.Empty;
                int wy = originY + y;
                for (int x = 0; x < width; x++)
                {
                    char ch = x < row.Length ? row[x] : '.';
                    if (ch == '.' || !structureLegend.TryGetValue(ch, out StructureType stType) || stType == StructureType.None)
                    {
                        continue;
                    }

                    structures.Add(new HandCraftedStructurePlacement(originX + x, wy, stType, floorGrid[y, x]));
                }
            }
        }

        Dictionary<long, List<HandCraftedPropPlacement>> propsByChunk = [];
        if (root.TryGetProperty("propRows", out JsonElement propRows))
        {
            for (int y = 0; y < height; y++)
            {
                string row = propRows[y].GetString() ?? string.Empty;
                int wy = originY + y;
                for (int x = 0; x < width; x++)
                {
                    char ch = x < row.Length ? row[x] : '.';
                    if (ch == '.' || !propLegend.TryGetValue(ch, out (MapPropType Type, float Scale) prop) || prop.Type == MapPropType.None)
                    {
                        continue;
                    }

                    int wx = originX + x;
                    long chunkKey = Chunk2D.PackKey(Chunk2D.ToChunkCoord(wx), Chunk2D.ToChunkCoord(wy));
                    if (!propsByChunk.TryGetValue(chunkKey, out List<HandCraftedPropPlacement>? list))
                    {
                        list = [];
                        propsByChunk[chunkKey] = list;
                    }

                    list.Add(new HandCraftedPropPlacement(wx, wy, prop.Type, prop.Scale));
                }
            }
        }

        List<HandCraftedNpcPlacement> npcs = [];
        if (root.TryGetProperty("npcs", out JsonElement npcsEl))
        {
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
        }

        return new HandCraftedMapTemplate(
            mapId,
            originX,
            originY,
            width,
            height,
            spawnTile,
            dockTile,
            tiles,
            structures,
            propsByChunk,
            npcs);
    }

    private static Dictionary<char, (BiomeType Biome, byte Height, bool IsSolid)> ParseTerrainLegend(JsonElement legendEl)
    {
        Dictionary<char, (BiomeType, byte, bool)> map = [];
        foreach (JsonProperty prop in legendEl.EnumerateObject())
        {
            if (prop.Name.Length == 0)
            {
                continue;
            }

            char key = prop.Name[0];
            BiomeType biome = Enum.Parse<BiomeType>(prop.Value.GetProperty("biome").GetString()!, ignoreCase: true);
            byte height = prop.Value.TryGetProperty("height", out JsonElement hEl) ? hEl.GetByte() : (byte)2;
            bool isSolid = prop.Value.TryGetProperty("solid", out JsonElement sEl) && sEl.GetBoolean();
            map[key] = (biome, height, isSolid);
        }

        return map;
    }

    private static Dictionary<char, StructureType> ParseStructureLegend(JsonElement legendEl)
    {
        Dictionary<char, StructureType> map = [];
        foreach (JsonProperty prop in legendEl.EnumerateObject())
        {
            if (prop.Name.Length == 0)
            {
                continue;
            }

            StructureType type = Enum.Parse<StructureType>(prop.Value.GetString()!, ignoreCase: true);
            map[prop.Name[0]] = type;
        }

        return map;
    }

    private static Dictionary<char, (MapPropType Type, float Scale)> ParsePropLegend(JsonElement legendEl)
    {
        Dictionary<char, (MapPropType, float)> map = [];
        foreach (JsonProperty prop in legendEl.EnumerateObject())
        {
            if (prop.Name.Length == 0)
            {
                continue;
            }

            MapPropType type = Enum.Parse<MapPropType>(prop.Value.GetProperty("type").GetString()!, ignoreCase: true);
            float scale = prop.Value.TryGetProperty("scale", out JsonElement scEl) ? scEl.GetSingle() : 1.0f;
            map[prop.Name[0]] = (type, scale);
        }

        return map;
    }
}
