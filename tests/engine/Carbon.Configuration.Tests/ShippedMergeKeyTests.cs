// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Carbon.Configuration.Merging;
using FluentAssertions;
using Xunit;

namespace Carbon.Configuration.Tests;

/// <summary>How a mod overlay merges every array of objects the game ships (ADR-069).</summary>
public sealed class ShippedMergeKeyTests
{
    private const string Appended = "";

    // "document:path" of every array that holds objects, and the key it merges by. "[]" steps into an element.
    private static readonly Dictionary<string, string> s_expected = new(StringComparer.Ordinal)
    {
        ["achievements:achievements"] = Appended,
        ["economy:vendor.consumablePriceBands"] = Appended,
        ["economy:guild.vaultLevels"] = Appended,
        ["economy:designTargets.goldPerHour"] = Appended,
        ["economy:designTargets.diamondsPerHour"] = Appended,
        ["economy:designTargets.netGoldPerHour"] = Appended,
        ["economy:designTargets.sinkShare"] = Appended,
        ["economy:playerModel.stages"] = Appended,
        ["economy:playerModel.stages[].consumables"] = Appended,
        ["enchantments:ranks"] = Appended,
        ["enchantments:families"] = "id",
        ["enchantments:enchants"] = "id",
        ["enhancement:tiers"] = Appended,
        ["enhancement:levels"] = Appended,
        ["enhancement:protections"] = Appended,
        ["farming:crops"] = Appended,
        ["festival:festivals"] = Appended,
        ["festival:festivals[].offers"] = Appended,
        ["festival:festivals[].decorations"] = Appended,
        ["fishing:rods"] = Appended,
        ["fishing:fish"] = Appended,
        ["fishing:bait"] = Appended,
        ["food:"] = "itemId",
        ["gems:gems"] = Appended,
        ["item_bags:bags"] = "item",
        ["item_bags:bags[].contents"] = Appended,
        ["item_sets:sets"] = Appended,
        ["item_sets:sets[].bonuses"] = Appended,
        ["items:items"] = "id",
        ["loot:tables"] = "id",
        ["loot:tables[].guaranteed"] = Appended,
        ["loot:tables[].entries"] = Appended,
        ["lucky_wheel:wedges"] = "id",
        ["lucky_wheel_odds:wedges"] = "code",
        ["monsters:monsters"] = "id",
        ["monsters:monsters[].attacks"] = Appended,
        ["npcs:npcs"] = "archetypeId",
        ["pets:species"] = Appended,
        ["progression:experience.xpToNext"] = Appended,
        ["progression:skillTraining.ranks"] = Appended,
        ["progression:powerRealms.tiers"] = Appended,
        ["quests:quests"] = Appended,
        ["quests:quests[].items"] = Appended,
        ["races:races"] = "id",
        ["races:races[].bodies"] = Appended,
        ["races:races[].options"] = Appended,
        ["races:races[].options[].choices"] = Appended,
        ["recipes:recipes"] = "id",
        ["recipes:recipes[].ingredients"] = Appended,
        ["recipes:recipes[].outputs"] = Appended,
        ["recipes:fuels"] = "item",
        ["repair:families"] = "id",
        ["repair:families[].materials"] = Appended,
        ["rift:bands"] = Appended,
        ["seasons:events"] = Appended,
        ["skills:skills"] = "id",
        ["spawning:level.bands"] = Appended,
        ["spawning:ranks.tiers"] = Appended,
        ["spawning:ranks.eliteSpecies.chances"] = Appended,
        ["spawning:ranks.normal.chances"] = Appended,
        ["spawning:ranks.affixes"] = Appended,
        ["spawning:spawnTables"] = "biome",
        ["spawning:spawnTables[].entries"] = "monster",
        ["spawning:waterSpawnTables"] = "tier",
        ["spawning:waterSpawnTables[].entries"] = "monster",
        ["spawning:underworld.lake.entries"] = "monster",
        ["spawning:landBossLairs"] = "monster",
        ["status_effects:effects"] = "key",
        ["status_effects:monsterProcs"] = "monster|effect",
        ["structures:structures"] = "id",
        ["structures:structures[].cost"] = Appended,
        ["tower:bands"] = Appended,
        ["tower:heights"] = Appended,
        ["traders:profiles"] = "id",
        ["traders:profiles[].entries"] = Appended,
        ["mines:bands"] = Appended,
        ["mines:kinds"] = Appended,
        ["mines:kinds[].replaces"] = Appended,
        ["mines:kinds[].scatter"] = Appended,
        ["mines:kinds[].traps"] = Appended,
        ["mines:traps"] = Appended,
        ["treasure:maps"] = Appended,
        ["treasure:maps[].materials"] = Appended,
        ["treasure:mineBands"] = Appended,
        ["treasure:mineBands[].crypt"] = Appended,
        ["treasure:mineBands[].cache"] = Appended,
        ["treasure:greatRocks.bands"] = Appended,
        ["treasure:greatRocks.bands[].contents"] = Appended,
        ["village_chests:house.loot"] = Appended,
        ["village_chests:smithy.loot"] = Appended,
        ["village_chests:store.loot"] = Appended,
        ["village_chests:oreExchange.loot"] = Appended,
        ["village_chests:foodMarket.loot"] = Appended,
        ["village_chests:shrine.loot"] = Appended,
        ["world_boss:species"] = Appended,
        ["world_boss:materials"] = Appended,
        ["worlds:worlds"] = "worldId",
        ["worlds:worlds[].portals"] = Appended,
    };

    [Fact]
    public void EveryShippedArrayOfObjects_MergesByItsKeyOrIsAppended()
    {
        Dictionary<string, List<Step[]>> found = Shipped();

        found.Keys.Should().BeEquivalentTo(s_expected.Keys, "a new array needs a decision on how a mod changes it");
        List<string> wrong = [];
        foreach ((string array, List<Step[]> routes) in found)
        {
            // Below an appended array an overlay cannot reach the element it means, so nothing there is merged.
            if (ParentsAreKeyed(array, routes[0]) && !Behaves(array, routes[0], s_expected[array]))
            {
                wrong.Add(array);
            }
        }

        wrong.Should().BeEmpty();
    }

    [Theory]
    [InlineData("recipes", "fuels", "item", "coal")]
    [InlineData("spawning", "landBossLairs", "monster", "moss_colossus")]
    public void Overlay_NamingAFuelOrALairAsTheDocumentDoes_ChangesThenRemovesThatOne(string document, string array, string key, string fallback)
    {
        byte[] shipped = File.ReadAllBytes(Path.Combine(ConfigDirectory(), document + ".json"));
        JsonArray before = JsonNode.Parse(shipped)![array]!.AsArray();
        string named = before.Any(e => (string?)e![key] == fallback) ? fallback : (string)before[0]![key]!;

        JsonArray changed = Merged(shipped, document, $$$"""{"{{{array}}}":[{"{{{key}}}":"{{{named}}}","probe":1}]}""", array);
        JsonArray removed = Merged(shipped, document, $$$"""{"{{{array}}}":[{"{{{key}}}":"{{{named}}}","$remove":true}]}""", array);

        changed.Count.Should().Be(before.Count);
        changed.Single(e => (string?)e![key] == named)!["probe"]!.GetValue<int>().Should().Be(1);
        removed.Count.Should().Be(before.Count - 1);
        removed.Should().NotContain(e => (string?)e![key] == named);
    }

    private static JsonArray Merged(byte[] shipped, string document, string overlay, string array) =>
        JsonNode.Parse(ConfigJsonMerger.Merge(shipped, Encoding.UTF8.GetBytes(overlay), document))![array]!.AsArray();

    private static bool ParentsAreKeyed(string array, Step[] route)
    {
        string document = array[..array.IndexOf(':', StringComparison.Ordinal)];
        for (int i = 0; i < route.Length; i++)
        {
            if (route[i].Property is null && s_expected[$"{document}:{PathOf(route.AsSpan(0, i))}"] == Appended)
            {
                return false;
            }
        }

        return true;
    }

    // Lays an element holding only the key of the first one over the shipped document: a keyed array changes that
    // element and keeps its length, an appended one grows by one.
    private static bool Behaves(string array, Step[] route, string key)
    {
        string document = array[..array.IndexOf(':', StringComparison.Ordinal)];
        byte[] shipped = File.ReadAllBytes(Path.Combine(ConfigDirectory(), document + ".json"));
        JsonArray before = At(JsonNode.Parse(shipped)!, route);
        JsonObject first = before.OfType<JsonObject>().First();

        JsonObject probe = new() { ["probe"] = true };
        foreach (string name in key.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            probe[name] = first[name]!.DeepClone();
        }

        JsonNode overlay = new JsonArray(probe);
        JsonNode root = JsonNode.Parse(shipped)!;
        for (int i = route.Length - 1; i >= 0; i--)
        {
            if (route[i].Property is { } property)
            {
                overlay = new JsonObject { [property] = overlay };
                continue;
            }

            // The element stepped into, named by its parent's key.
            string parentKey = s_expected[$"{document}:{PathOf(route.AsSpan(0, i))}"];
            JsonObject element = (JsonObject)At(root, route.AsSpan(0, i))[route[i].Index]!;
            JsonObject wrapper = (JsonObject)overlay;
            foreach (string name in parentKey.Split('|'))
            {
                wrapper[name] = element[name]!.DeepClone();
            }

            overlay = new JsonArray(wrapper);
        }

        JsonArray after = At(JsonNode.Parse(ConfigJsonMerger.Merge(shipped, Encoding.UTF8.GetBytes(overlay.ToJsonString()), document))!, route);
        if (key == Appended)
        {
            return after.Count == before.Count + 1;
        }

        return after.Count == before.Count && after.OfType<JsonObject>().Count(e => e.ContainsKey("probe")) == 1;
    }

    private static JsonArray At(JsonNode node, ReadOnlySpan<Step> route)
    {
        foreach (Step step in route)
        {
            node = step.Property is { } property ? node[property]! : node[step.Index]!;
        }

        return node.AsArray();
    }

    private static string PathOf(ReadOnlySpan<Step> route)
    {
        StringBuilder path = new();
        foreach (Step step in route)
        {
            _ = step.Property is { } property ? path.Append(path.Length == 0 ? string.Empty : ".").Append(property) : path.Append("[]");
        }

        return path.ToString();
    }

    private static Dictionary<string, List<Step[]>> Shipped()
    {
        Dictionary<string, List<Step[]>> found = new(StringComparer.Ordinal);
        foreach (string file in Directory.GetFiles(ConfigDirectory(), "*.json"))
        {
            Walk(Path.GetFileNameWithoutExtension(file), JsonNode.Parse(File.ReadAllBytes(file)), [], found);
        }

        return found;
    }

    private static void Walk(string document, JsonNode? node, List<Step> route, Dictionary<string, List<Step[]>> found)
    {
        if (node is JsonObject obj)
        {
            foreach ((string name, JsonNode? child) in obj)
            {
                route.Add(new Step(name, 0));
                Walk(document, child, route, found);
                route.RemoveAt(route.Count - 1);
            }
        }
        else if (node is JsonArray array)
        {
            if (array.Any(e => e is JsonObject))
            {
                string id = $"{document}:{PathOf(route.ToArray())}";
                if (!found.TryGetValue(id, out List<Step[]>? routes))
                {
                    found[id] = routes = [];
                }

                routes.Add([.. route]);
            }

            for (int i = 0; i < array.Count; i++)
            {
                route.Add(new Step(null, i));
                Walk(document, array[i], route, found);
                route.RemoveAt(route.Count - 1);
            }
        }
    }

    private static string ConfigDirectory()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "resources", "config");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("resources/config not found above the test output directory.");
    }

    private readonly record struct Step(string? Property, int Index);
}
