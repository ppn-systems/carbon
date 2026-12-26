// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Tests;

/// <summary>Loads the shipped <c>resources/config</c> creature files once per test run.</summary>
internal static class CreatureTestData
{
    public static string MonstersJson => File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "monsters.json"));

    public static string SpawningJson => File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "spawning.json"));

    public static MonsterCatalog LoadCatalog() => MonsterCompiler.LoadFromJson(MonstersJson);

    public static SpawningConfig LoadSpawning() => SpawningCompiler.LoadFromJson(SpawningJson);

    public static Dictionary<string, (int MinLevel, int MaxLevel)> LoadLootBands()
    {
        Dictionary<string, (int MinLevel, int MaxLevel)> bands = new(StringComparer.Ordinal);
        string path = Path.Combine(RepositoryPaths.ConfigDirectory, "loot.json");
        if (!File.Exists(path))
        {
            return bands;
        }

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        foreach (JsonElement table in doc.RootElement.GetProperty("tables").EnumerateArray())
        {
            if (table.TryGetProperty("minLevel", out JsonElement min) && table.TryGetProperty("maxLevel", out JsonElement max))
            {
                bands[table.GetProperty("id").GetString()!] = (min.GetInt32(), max.GetInt32());
            }
        }

        return bands;
    }

    public static HashSet<string> LoadLootTableIds()
    {
        HashSet<string> ids = new(StringComparer.Ordinal);
        string path = Path.Combine(RepositoryPaths.ConfigDirectory, "loot.json");
        if (!File.Exists(path))
        {
            return ids;
        }

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        foreach (JsonElement table in doc.RootElement.GetProperty("tables").EnumerateArray())
        {
            ids.Add(table.GetProperty("id").GetString()!);
        }

        return ids;
    }
}

/// <summary>Deterministic spawn surface: walkable everywhere, one biome everywhere.</summary>
internal sealed class FixedBiomeSampler(BiomeKind biome) : ISpawnSurface
{
    public bool TrySampleSpawnBiome(Vector2 worldPosition, out BiomeKind sampled)
    {
        sampled = biome;
        return true;
    }
}
