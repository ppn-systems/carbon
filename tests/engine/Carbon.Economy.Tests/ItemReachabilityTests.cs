// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Carbon.Items.Rift;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>
/// Every item in the shipped configs can be obtained and, unless it is gear or a consumable, used for something; every
/// loot table is reachable. Loot only counts as a source when a monster actually uses its table, so an orphaned table
/// cannot hide an unobtainable item (the way <c>blood_vial</c> once only dropped from a table no monster used).
/// </summary>
public sealed class ItemReachabilityTests
{
    // Gear and consumables are used by equipping or eating them.
    private static readonly HashSet<string> s_selfUsedCategories = new(StringComparer.Ordinal) { "weapon", "armor", "tool", "accessory", "consumable" };

    [Fact]
    public void Monsters_EveryLootTableId_NamesAShippedTable()
    {
        HashSet<string> tables = TableIds();
        string[] missing = [.. MonsterTables().Where(m => !tables.Contains(m.Table)).Select(m => $"{m.Monster} -> {m.Table}")];

        missing.Should().BeEmpty("every monster must resolve a loot table");
    }

    [Fact]
    public void LootTables_EveryTable_IsUsedByAMonster()
    {
        HashSet<string> used = [.. MonsterTables().Select(m => m.Table)];
        used.Add("defence_reward"); // Rolled by a won defence battle (ADR-096), not by a monster.
        used.Add("outpost_chest"); // Fills the old chest of a freed outpost (ADR-205 D9).
        used.Add("sea_chest"); // Fills the chest of a wreck or a sunken temple (ADR-211 D5).
        string[] orphaned = [.. TableIds().Where(id => !used.Contains(id))];

        orphaned.Should().BeEmpty("a loot table no monster uses is dead data, and its drops cannot be obtained");
    }

    [Fact]
    public void Items_EveryItem_HasASource()
    {
        Dictionary<string, List<string>> sources = Sources();
        string[] unobtainable = [.. ItemCodes().Where(code => !sources.ContainsKey(code))];

        unobtainable.Should().BeEmpty("every item needs a monster drop, recipe, trader, prop harvest or spoil source");
    }

    [Theory]
    [InlineData("blood_vial")]
    [InlineData("shade_pelt")]
    [InlineData("panther_claw")]
    public void Items_ShadePantherDrops_ComeFromAMonster(string code) =>
        Sources().Should().ContainKey(code).WhoseValue.Should().Contain(s => s.StartsWith("monster:", StringComparison.Ordinal), $"{code} drops from a monster");

    [Theory]
    [InlineData("blood_amulet", "blood_vial")]
    [InlineData("shadeclaw_ring", "panther_claw")]
    public void Recipes_AccessoryFromMonsterParts_IsCraftableFromObtainableItems(string output, string part)
    {
        Dictionary<string, List<string>> sources = Sources();
        using JsonDocument recipes = JsonDocument.Parse(ShippedConfig.Read("recipes.json"));
        JsonElement recipe = recipes.RootElement.GetProperty("recipes").EnumerateArray()
            .First(r => r.GetProperty("outputs").EnumerateArray().Any(o => o.GetProperty("item").GetString() == output));
        string[] ingredients = [.. recipe.GetProperty("ingredients").EnumerateArray().Select(i => i.GetProperty("item").GetString()!)];

        ingredients.Should().Contain(part);
        ingredients.Where(i => !sources.ContainsKey(i)).Should().BeEmpty($"every ingredient of {output} must be obtainable");
    }

    [Fact]
    public void Items_EveryMaterial_HasASink()
    {
        HashSet<string> sinks = Sinks();
        string[] unused = [.. Items()
            .Where(i => !s_selfUsedCategories.Contains(i.Category) && !sinks.Contains(i.Code))
            .Select(i => i.Code)];

        unused.Should().BeEmpty("a material must feed a recipe, fuel, repair, forge, enchanting, building or planting");
    }

    private static Dictionary<string, List<string>> Sources()
    {
        Dictionary<string, List<string>> sources = new(StringComparer.Ordinal);
        void Add(string code, string why)
        {
            if (!sources.TryGetValue(code, out List<string>? list))
            {
                sources[code] = list = [];
            }

            list.Add(why);
        }

        Dictionary<string, string> monsterByTable = [];
        foreach ((string monster, string table) in MonsterTables())
        {
            monsterByTable.TryAdd(table, monster);
        }

        using (JsonDocument loot = JsonDocument.Parse(ShippedConfig.Read("loot.json")))
        {
            foreach (JsonElement table in loot.RootElement.GetProperty("tables").EnumerateArray())
            {
                if (!monsterByTable.TryGetValue(table.GetProperty("id").GetString()!, out string? monster))
                {
                    continue;
                }

                foreach (JsonElement entry in table.GetProperty("guaranteed").EnumerateArray().Concat(table.GetProperty("entries").EnumerateArray()))
                {
                    Add(entry.GetProperty("item").GetString()!, "monster:" + monster);
                }

                // A boss's signature piece drops by its own chance, beside the weighted entries (prompt 127).
                if (table.TryGetProperty("signature", out JsonElement signature))
                {
                    Add(signature.GetProperty("item").GetString()!, "monster:" + monster);
                }
            }
        }

        using (JsonDocument fishing = JsonDocument.Parse(ShippedConfig.Read("fishing.json")))
        {
            foreach (JsonElement fish in fishing.RootElement.GetProperty("fish").EnumerateArray())
            {
                Add(fish.GetProperty("item").GetString()!, "fishing");
            }

            foreach (JsonElement rubbish in fishing.RootElement.GetProperty("rubbish").GetProperty("items").EnumerateArray())
            {
                Add(rubbish.GetString()!, "fishing");
            }
        }

        using (JsonDocument treasure = JsonDocument.Parse(ShippedConfig.Read("treasure.json")))
        {
            foreach (JsonElement map in treasure.RootElement.GetProperty("maps").EnumerateArray())
            {
                // Elites, bosses, crypt chests and fishing hand out the maps (ADR-088 D6).
                Add(map.GetProperty("item").GetString()!, "treasure");
            }
        }

        using (JsonDocument recipes = JsonDocument.Parse(ShippedConfig.Read("recipes.json")))
        {
            foreach (JsonElement recipe in recipes.RootElement.GetProperty("recipes").EnumerateArray())
            {
                foreach (JsonElement output in recipe.GetProperty("outputs").EnumerateArray())
                {
                    Add(output.GetProperty("item").GetString()!, "recipe:" + recipe.GetProperty("code").GetString());
                }
            }
        }

        using (JsonDocument traders = JsonDocument.Parse(ShippedConfig.Read("traders.json")))
        {
            foreach (JsonElement profile in traders.RootElement.GetProperty("profiles").EnumerateArray())
            {
                if (profile.TryGetProperty("entries", out JsonElement entries))
                {
                    foreach (JsonElement entry in entries.EnumerateArray())
                    {
                        Add(entry.GetProperty("item").GetString()!, "trader:" + profile.GetProperty("id").GetString());
                    }
                }
            }
        }

        using (JsonDocument props = JsonDocument.Parse(ShippedConfig.Read("props.json")))
        {
            foreach (JsonProperty prop in props.RootElement.GetProperty("harvest").EnumerateObject())
            {
                Add(prop.Value.GetProperty("item").GetString()!, "prop:" + prop.Name);
                if (prop.Value.TryGetProperty("bonus", out JsonElement bonus))
                {
                    Add(bonus.GetProperty("item").GetString()!, "prop:" + prop.Name);
                }
            }

            // Felled trees and dug-up stumps drop saplings (ADR-040 D1).
            if (props.RootElement.GetProperty("trees").GetProperty("mature").GetProperty("saplingChance").GetSingle() > 0f)
            {
                Add("sapling", "prop:trees");
            }
        }

        // A farm plot turns a seed into its crop and a seed (ADR-103).
        foreach ((string seed, string produce) in Crops())
        {
            Add(produce, "farm:" + seed);
            Add(seed, "farm:" + seed);
        }

        using (JsonDocument food = JsonDocument.Parse(ShippedConfig.Read("food.json")))
        {
            foreach (JsonElement entry in food.RootElement.EnumerateArray())
            {
                string spoilsInto = entry.GetProperty("spoilsInto").GetString()!;
                if (spoilsInto.Length > 0)
                {
                    Add(spoilsInto, "spoil:" + entry.GetProperty("itemId").GetString());
                }
            }
        }

        // An event's token drops while it runs and its goods come from the festival keeper (ADR-109 D2, D3).
        using (JsonDocument festival = JsonDocument.Parse(ShippedConfig.Read("festival.json")))
        {
            foreach (JsonElement season in festival.RootElement.GetProperty("festivals").EnumerateArray())
            {
                Add(season.GetProperty("token").GetString()!, "season_drop");
                foreach (JsonElement offer in season.GetProperty("offers").EnumerateArray())
                {
                    Add(offer.GetProperty("item").GetString()!, "festival_keeper");
                }
            }
        }

        // A cleared rift pays shards (ADR-120); the code is RiftRules.ShardItem, which the server grants.
        using (JsonDocument rift = JsonDocument.Parse(ShippedConfig.Read("rift.json")))
        {
            if (rift.RootElement.GetProperty("bands").GetArrayLength() > 0)
            {
                Add(RiftRules.ShardItem, "rift");
            }
        }

        // A fifth floor of the tower pays its height's bag, a tenth the gem bag besides (ADR-230 D4).
        using (JsonDocument tower = JsonDocument.Parse(ShippedConfig.Read("tower.json")))
        {
            foreach (JsonElement height in tower.RootElement.GetProperty("heights").EnumerateArray())
            {
                Add(height.GetProperty("bag").GetString()!, "tower");
                Add(height.GetProperty("gemBag").GetString()!, "tower");
            }
        }

        // The forge cuts a rough gem into these and combines them upwards (ADR-093 D3).
        foreach (string gem in GemCodes())
        {
            Add(gem, "gem_workshop");
        }

        return sources;
    }

    private static HashSet<string> Sinks()
    {
        HashSet<string> sinks = new(StringComparer.Ordinal);
        using (JsonDocument recipes = JsonDocument.Parse(ShippedConfig.Read("recipes.json")))
        {
            foreach (JsonElement recipe in recipes.RootElement.GetProperty("recipes").EnumerateArray())
            {
                foreach (JsonElement ingredient in recipe.GetProperty("ingredients").EnumerateArray())
                {
                    _ = sinks.Add(ingredient.GetProperty("item").GetString()!);
                }
            }

            CollectStrings(recipes.RootElement.GetProperty("fuels"), sinks);
        }

        foreach (string document in (string[])["repair.json", "enhancement.json", "enchantments.json", "structures.json", "lucky_wheel.json", "festival.json"])
        {
            using JsonDocument json = JsonDocument.Parse(ShippedConfig.Read(document));
            CollectStrings(json.RootElement, sinks);
        }

        // A gem is set into gear or combined (ADR-093).
        sinks.UnionWith(GemCodes());

        // A drill bit is spent on a socket (ADR-197 D6).
        using (JsonDocument gems = JsonDocument.Parse(ShippedConfig.Read("gems.json")))
        {
            _ = sinks.Add(gems.RootElement.GetProperty("drill").GetProperty("bit").GetString()!);
        }

        // Seeds are planted in farm plots (ADR-103).
        sinks.UnionWith(Crops().Select(c => c.Seed));

        // Bait goes on a fishing hook (ADR-209 D8).
        using (JsonDocument fishing = JsonDocument.Parse(ShippedConfig.Read("fishing.json")))
        {
            sinks.UnionWith(fishing.RootElement.GetProperty("bait").EnumerateArray().Select(b => b.GetProperty("item").GetString()!));
        }

        // Saplings are planted (ADR-040).
        _ = sinks.Add("sapling");
        return sinks;
    }

    private static (string Seed, string Produce)[] Crops()
    {
        using JsonDocument farming = JsonDocument.Parse(ShippedConfig.Read("farming.json"));
        return [.. farming.RootElement.GetProperty("crops").EnumerateArray().Select(c => (c.GetProperty("seed").GetString()!, c.GetProperty("produce").GetString()!))];
    }

    private static IEnumerable<string> GemCodes()
    {
        using JsonDocument gems = JsonDocument.Parse(ShippedConfig.Read("gems.json"));
        string[] kinds = [.. gems.RootElement.GetProperty("gems").EnumerateArray().Select(g => g.GetProperty("kind").GetString()!)];
        return kinds.SelectMany(kind => Enumerable.Range(1, Gem.Levels).Select(level => $"{kind.ToLowerInvariant()}_{level}"));
    }

    private static void CollectStrings(JsonElement element, HashSet<string> into)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                _ = into.Add(property.Name);
                CollectStrings(property.Value, into);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                CollectStrings(item, into);
            }
        }
        else if (element.ValueKind == JsonValueKind.String)
        {
            _ = into.Add(element.GetString()!);
        }
    }

    private static HashSet<string> TableIds()
    {
        using JsonDocument loot = JsonDocument.Parse(ShippedConfig.Read("loot.json"));
        return [.. loot.RootElement.GetProperty("tables").EnumerateArray().Select(t => t.GetProperty("id").GetString()!)];
    }

    private static (string Monster, string Table)[] MonsterTables()
    {
        using JsonDocument monsters = JsonDocument.Parse(ShippedConfig.Read("monsters.json"));
        return [.. monsters.RootElement.GetProperty("monsters").EnumerateArray()
            .Select(m => (m.GetProperty("id").GetString()!, m.GetProperty("lootTableId").GetString()!))];
    }

    private static string[] ItemCodes() => [.. Items().Select(i => i.Code)];

    private static (string Code, string Category)[] Items()
    {
        using JsonDocument items = JsonDocument.Parse(ShippedConfig.Read("items.json"));
        return [.. items.RootElement.GetProperty("items").EnumerateArray()
            .Select(i => (i.GetProperty("code").GetString()!, i.GetProperty("category").GetString()!))];
    }
}
