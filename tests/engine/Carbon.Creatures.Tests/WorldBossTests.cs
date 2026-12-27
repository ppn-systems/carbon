// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using FluentAssertions;
using Xunit;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Testing;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Tests;

/// <summary>
/// Prompt #14 land world bosses (archetypes 126-128): each owns a region lair, drops a unique catalyst used by the forge
/// and an existing recipe, and telegraphs its big hits.
/// </summary>
public sealed class WorldBossTests
{
    // (boss id, archetype id, unique drop, lair biomes).
    private static readonly (string Id, ushort Archetype, string UniqueItem, string[] Biomes)[] s_newBosses =
    [
        ("elder_rootwarden", 126, "rootwarden_heart", ["AncientForest", "BlossomWoods"]),
        ("mire_matriarch", 127, "matriarch_gland", ["MistySwamp", "TropicalJungle"]),
        ("tempest_roc", 128, "tempest_plume", ["AlpinePeaks"]),
    ];

    [Fact]
    public void BossLairs_EveryNewBoss_HasLairAndLoot()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        SpawningConfig spawning = CreatureTestData.LoadSpawning();
        BossLairConfig peer = spawning.LandBossLairs.Single(l => l.Monster == "crimson_overlord");
        Dictionary<string, JsonElement> lootTables = LoadLootTables();

        foreach ((string id, ushort archetype, string uniqueItem, string[] biomes) in s_newBosses)
        {
            catalog.TryGetIndex(id, out ushort index).Should().BeTrue($"{id} is in monsters.json");
            MonsterDefinition boss = catalog.GetDefinition(index);
            boss.IsBoss.Should().BeTrue(id);
            boss.ArchetypeId.Should().Be(archetype, id);
            boss.Stats.Hp.Should().BeInRange(2400f, 3200f, $"{id} is tuned against the existing bosses");
            boss.Attacks.Count.Should().BeInRange(3, 4, $"{id} has a readable 3-4 attack kit");
            boss.Attacks.Should().OnlyContain(a => a.SummonCount == 0, $"{id} summons nothing");
            boss.PreferredBiomes.Select(b => b.ToString()).Should().BeEquivalentTo(biomes, id);

            BossLairConfig lair = spawning.LandBossLairs.Single(l => l.Monster == id);
            lair.Biomes.Should().BeEquivalentTo(biomes, $"{id} lairs in its own region");
            lair.Biomes.Should().NotContain("SkyAbyss", "SkyAbyss is the monster-free void around Skyhaven");
            lair.LairChance.Should().BeInRange(0.35f, 0.4f, id);
            lair.RespawnTicks.Should().Be(peer.RespawnTicks, id);
            lair.IdleDespawnTicks.Should().Be(peer.IdleDespawnTicks, id);
            lair.CombatGraceTicks.Should().Be(peer.CombatGraceTicks, id);

            lootTables.Should().ContainKey(boss.LootTableId, $"{id} has a loot table");
            JsonElement table = lootTables[boss.LootTableId];
            table.GetProperty("boss").GetBoolean().Should().BeTrue($"{id} uses the boss loot multipliers");
            table.GetProperty("guaranteed").EnumerateArray().Select(e => e.GetProperty("item").GetString())
                .Should().NotContain(uniqueItem, $"{uniqueItem} is a rare catalyst, not a per-kill guarantee");
            JsonElement unique = table.GetProperty("entries").EnumerateArray().Single(e => e.GetProperty("item").GetString() == uniqueItem);
            unique.GetProperty("max").GetInt32().Should().Be(1, $"{id} drops at most one {uniqueItem} per roll");
        }
    }

    [Fact]
    public void BossLoot_UniqueItem_UsedInRecipe()
    {
        Dictionary<string, JsonElement> items = LoadItemsByCode();
        HashSet<string> recipeIngredients = LoadRecipeIngredients();
        Dictionary<string, int> forgeLevels = LoadForgeMaterialLevels();

        foreach ((string id, _, string uniqueItem, _) in s_newBosses)
        {
            items.Should().ContainKey(uniqueItem, $"{id}'s unique drop is in items.json");
            JsonElement item = items[uniqueItem];
            item.GetProperty("rarity").GetString().Should().Be("epic", uniqueItem);
            item.GetProperty("vendorBuyable").GetBoolean().Should().BeFalse($"{uniqueItem} only comes from {id}");
            item.GetProperty("basePrice").GetInt32().Should().BeGreaterThanOrEqualTo(400, $"{uniqueItem} sells above every regular monster material (rough_gem 150)");

            recipeIngredients.Should().Contain(uniqueItem, $"{uniqueItem} is consumed by at least one recipe");
            forgeLevels.Should().ContainKey(uniqueItem, $"{uniqueItem} is a forge catalyst (upgrade path)");
            forgeLevels[uniqueItem].Should().BeGreaterThanOrEqualTo(6, $"{uniqueItem} gates high forge levels (+7..+10)");
        }

    }

    [Theory]
    [InlineData("sun_scarab_pharaoh", 138, "pharaoh_ankh")]
    [InlineData("tidecaller_hydra", 139, "hydra_fang")]
    [InlineData("gnoll_warchief", 140, "warchief_banner")]
    public void PhasedBoss_Round4_HasPhasesSummonsLairAndTrophy(string id, int archetype, string trophy)
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        SpawningConfig spawning = CreatureTestData.LoadSpawning();
        BossLairConfig peer = spawning.LandBossLairs.Single(l => l.Monster == "crimson_overlord");
        MonsterDefinition boss = catalog.GetDefinition(catalog.GetIndex(id));

        boss.IsBoss.Should().BeTrue();
        boss.ArchetypeId.Should().Be((ushort)archetype);
        boss.Stats.Hp.Should().BeInRange(2400f, 3200f, "tuned against the existing bosses");
        boss.Attacks.Should().Contain(a => a.MaxHpFraction > 0f && a.MaxHpFraction < 1f, "a later phase unlocks below a health threshold");
        boss.Attacks.Should().Contain(a => a.MaxHpFraction <= 0f && a.MinHpFraction <= 0f, "one move is always available");
        foreach (AttackProfileDefinition summon in boss.Attacks.Where(a => a.SummonCount > 0))
        {
            catalog.TryGetIndex(summon.SummonMonsterId!, out ushort minion).Should().BeTrue($"{id} summons a real monster");
            catalog.GetDefinition(minion).IsBoss.Should().BeFalse("a boss never summons a boss");
        }

        boss.Attacks.Should().Contain(a => a.SummonCount > 0, $"{id} calls minions in a later phase");
        BossLairConfig lair = spawning.LandBossLairs.Single(l => l.Monster == id);
        lair.Biomes.Should().BeEquivalentTo(boss.PreferredBiomes.Select(b => b.ToString()), "the lair is in the boss's own region");
        lair.RespawnTicks.Should().Be(peer.RespawnTicks);
        lair.IdleDespawnTicks.Should().Be(peer.IdleDespawnTicks);
        lair.CombatGraceTicks.Should().Be(peer.CombatGraceTicks);

        JsonElement table = LoadLootTables()[boss.LootTableId];
        table.GetProperty("boss").GetBoolean().Should().BeTrue();
        table.GetProperty("entries").EnumerateArray().Single(e => e.GetProperty("item").GetString() == trophy)
            .GetProperty("max").GetInt32().Should().Be(1, "at most one trophy per roll");
        JsonElement item = LoadItemsByCode()[trophy];
        item.GetProperty("rarity").GetString().Should().Be("epic");
        item.GetProperty("basePrice").GetInt32().Should().BeGreaterThanOrEqualTo(400);
        LoadRecipeIngredients().Should().Contain(trophy, "the trophy is consumed by a recipe");
    }

    [Fact]
    public void BossAttacks_BigHits_HaveReadableWindup()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        List<MonsterDefinition> bosses = [.. catalog.Definitions.ToArray().Where(d => d.IsBoss)];
        bosses.Select(b => b.Id).Should().Contain(s_newBosses.Select(b => b.Id));

        foreach (MonsterDefinition boss in bosses)
        {
            for (int i = 0; i < boss.Attacks.Count; i++)
            {
                AttackProfileDefinition attack = boss.Attacks[i];
                if (attack.DamageMultiplier >= 2f)
                {
                    attack.WindupTicks.Should().BeGreaterThanOrEqualTo(18u, $"{boss.Id} attack #{i} ({attack.Kind}, x{attack.DamageMultiplier}) must be telegraphed");
                }
            }
        }
    }

    [Theory]
    [InlineData(MonsterRank.Boss, 45f, 100f, true)]
    [InlineData(MonsterRank.Boss, 46f, 100f, false)]
    [InlineData(MonsterRank.Boss, 0f, 100f, false)]
    [InlineData(MonsterRank.Boss, 10f, 0f, false)]
    [InlineData(MonsterRank.Mythic, 10f, 100f, false)]
    public void IsEnraged_BossHealth_MatchesBrainThreshold(MonsterRank rank, float health, float maxHealth, bool expected) =>
        BossEnrage.IsEnraged(rank, health, maxHealth).Should().Be(expected);

    private static Dictionary<string, JsonElement> LoadLootTables()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile("loot.json")));
        return doc.RootElement.GetProperty("tables").EnumerateArray()
            .ToDictionary(t => t.GetProperty("id").GetString()!, t => t.Clone(), StringComparer.Ordinal);
    }

    private static Dictionary<string, JsonElement> LoadItemsByCode()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile("items.json")));
        return doc.RootElement.GetProperty("items").EnumerateArray()
            .ToDictionary(i => i.GetProperty("code").GetString()!, i => i.Clone(), StringComparer.Ordinal);
    }

    private static HashSet<string> LoadRecipeIngredients()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile("recipes.json")));
        return [.. doc.RootElement.GetProperty("recipes").EnumerateArray()
            .SelectMany(r => r.GetProperty("ingredients").EnumerateArray())
            .Select(i => i.GetProperty("item").GetString()!)];
    }

    // Lowest current forge level ("from") whose step consumes each material: shared materials, and each item tier's
    // catalyst on the levels that spend catalysts (enhancement.json tiers[], ADR-024 D8).
    private static Dictionary<string, int> LoadForgeMaterialLevels()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile("enhancement.json")));
        Dictionary<string, int> levels = new(StringComparer.Ordinal);
        int firstCatalystLevel = int.MaxValue;
        foreach (JsonElement level in doc.RootElement.GetProperty("levels").EnumerateArray())
        {
            int from = level.GetProperty("from").GetInt32();
            if (level.TryGetProperty("catalysts", out JsonElement catalysts) && catalysts.GetInt32() > 0)
            {
                firstCatalystLevel = Math.Min(firstCatalystLevel, from);
            }

            foreach (JsonElement material in level.GetProperty("materials").EnumerateArray())
            {
                string item = material.GetProperty("item").GetString()!;
                levels[item] = levels.TryGetValue(item, out int existing) ? Math.Min(existing, from) : from;
            }
        }

        if (firstCatalystLevel != int.MaxValue)
        {
            foreach (JsonElement tier in doc.RootElement.GetProperty("tiers").EnumerateArray())
            {
                string item = tier.GetProperty("catalyst").GetString()!;
                levels[item] = levels.TryGetValue(item, out int existing) ? Math.Min(existing, firstCatalystLevel) : firstCatalystLevel;
            }
        }

        return levels;
    }
}
