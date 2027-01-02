// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.App.Abstractions.World.Economy;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Topography;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the deep gives (ADR-227 D11): each new item is found somewhere and is good for something.</summary>
public sealed class DeepGoodsTests
{
    private const ulong Seed = 1337UL;

    private static readonly string[] s_new =
    [
        "lumen_cap", "black_pearl", "resonant_shard", "slagheart", "blindfin", "pale_eel", "cinder_salve", "hearthcap_stew",
        "pearl_broth", "deep_glow_tonic", "resonant_draught", "heartglow_lantern", "tide_pearl_charm", "slagheart_brooch",
    ];

    [Fact]
    public void EveryNewItem_HasASourceAndAUse()
    {
        using JsonDocument recipes = Config("recipes");
        using JsonDocument items = Config("items");
        List<JsonElement> all = [.. recipes.RootElement.GetProperty("recipes").EnumerateArray()];
        HashSet<string> made = [.. all.SelectMany(static r => Codes(r, "outputs"))];
        HashSet<string> needed = [.. all.SelectMany(static r => Codes(r, "ingredients"))];
        Dictionary<string, string> categories = items.RootElement.GetProperty("items").EnumerateArray()
            .ToDictionary(static i => i.GetProperty("code").GetString()!, static i => i.GetProperty("category").GetString()!);

        s_new.Should().OnlyContain(code => categories.ContainsKey(code));
        s_new.Where(code => !made.Contains(code) && !ItemSources.All.ContainsKey(code)).Should().BeEmpty("each is found or made");
        s_new.Where(code => !needed.Contains(code) && categories[code] == "resource")
            .Should().BeEmpty("a material that nothing asks for is no use");
    }

    [Theory]
    [InlineData("craft_tide_pearl_charm")]
    [InlineData("craft_slagheart_brooch")]
    public void AnAccessory_AsksForSomethingThatTheNearestWayDownDoesNotGive(string code)
    {
        using JsonDocument recipes = Config("recipes");
        using JsonDocument props = Config("props");
        List<JsonElement> all = [.. recipes.RootElement.GetProperty("recipes").EnumerateArray()];

        // Everything that the veins of the first tier give, where the nearest way down can be.
        HashSet<string> near = [];
        foreach (MapPropKind kind in VeinsOfTheFirstTier())
        {
            string name = JsonNamingPolicy.CamelCase.ConvertName(kind.ToString());
            if (props.RootElement.GetProperty("harvest").TryGetProperty(name, out JsonElement harvest))
            {
                _ = near.Add(harvest.GetProperty("item").GetString()!);
                if (harvest.TryGetProperty("bonus", out JsonElement bonus))
                {
                    _ = near.Add(bonus.GetProperty("item").GetString()!);
                }
            }
        }

        JsonElement accessory = all.Single(r => r.GetProperty("code").GetString() == code);

        near.Should().Contain("copper_ore", "the veins near the start are gathered");
        Raw(all, accessory).Should().Contain(
            item => (item == "emberite_ore" || item == "starfall_ore") && !near.Contains(item));
    }

    // What the ingredients are made of, smelted ingots taken apart.
    private static IEnumerable<string> Raw(List<JsonElement> recipes, JsonElement recipe)
    {
        foreach (string item in Codes(recipe, "ingredients"))
        {
            JsonElement smelt = recipes.FirstOrDefault(r =>
                item.EndsWith("_ingot", StringComparison.Ordinal) && Codes(r, "outputs").Contains(item));
            if (smelt.ValueKind == JsonValueKind.Undefined)
            {
                yield return item;
                continue;
            }

            foreach (string part in Codes(smelt, "ingredients"))
            {
                yield return part;
            }
        }
    }

    private static HashSet<MapPropKind> VeinsOfTheFirstTier()
    {
        UnderworldWorldGenerator generator = new(Seed);
        float tileSize = generator.Settings.TileSize;
        Chunk2D chunk = new(0, 0);
        HashSet<MapPropKind> kinds = [];
        for (int cy = -12; cy <= 12; cy++)
        {
            for (int cx = -12; cx <= 12; cx++)
            {
                generator.PopulateChunk(chunk, cx, cy);
                foreach (MapProp prop in chunk.Props)
                {
                    if (ZoneProgression.GetZoneTier(Seed, (int)Math.Floor(prop.WorldPosition.X / tileSize), (int)Math.Floor(prop.WorldPosition.Y / tileSize)) == 0)
                    {
                        _ = kinds.Add(prop.Type);
                    }
                }
            }
        }

        return kinds;
    }

    private static JsonDocument Config(string name) => JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile(name + ".json")));

    private static IEnumerable<string> Codes(JsonElement recipe, string list) =>
        recipe.GetProperty(list).EnumerateArray().Select(static line => line.GetProperty("item").GetString()!);
}
