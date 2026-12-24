// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Sources;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Items.Containers;
using Carbon.Items.Rift;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The "Found" line of a raw material. The client writes it from its own list, because loot, fishing and trader tables
/// are server-only; these tests hold that list to the shipped config.
/// </summary>
[Collection(GameTextGroup.Name)]
public sealed class MaterialSourceTests
{
    [Fact]
    public void EveryRawIngredientOfARecipe_HasASource()
    {
        using JsonDocument recipes = Config("recipes");
        List<JsonElement> all = [.. recipes.RootElement.GetProperty("recipes").EnumerateArray()];
        HashSet<string> crafted = [.. all.SelectMany(static r => Codes(r, "outputs"))];
        string[] raw = [.. all.SelectMany(static r => Codes(r, "ingredients")).Where(c => !crafted.Contains(c)).Distinct()];

        raw.Should().NotBeEmpty();
        raw.Where(static code => !ItemSources.All.TryGetValue(code, out ItemSource[]? sources) || sources.Length == 0)
            .Should().BeEmpty("a player must be able to learn where a material comes from");
    }

    [Fact]
    public void EverySourceNamed_GivesThatItemInTheShippedConfig()
    {
        using JsonDocument props = Config("props");
        using JsonDocument monsters = Config("monsters");
        using JsonDocument loot = Config("loot");
        using JsonDocument fishing = Config("fishing");
        using JsonDocument farming = Config("farming");
        using JsonDocument traders = Config("traders");
        using JsonDocument rift = Config("rift");

        bool Gives(string code, ItemSource source) => source.Kind switch
        {
            ItemSourceKind.Prop => props.RootElement.GetProperty("harvest").TryGetProperty(source.Id, out JsonElement prop) &&
                (Is(prop, "item", code) || (prop.TryGetProperty("bonus", out JsonElement bonus) && Is(bonus, "item", code))),
            ItemSourceKind.Monster => monsters.RootElement.GetProperty("monsters").EnumerateArray().Any(monster =>
                Is(monster, "id", source.Id) &&
                loot.RootElement.GetProperty("tables").EnumerateArray().Any(table =>
                    Is(table, "id", monster.GetProperty("lootTableId").GetString()!) &&
                    (Lists(table, "entries", code) || Lists(table, "guaranteed", code)))),
            ItemSourceKind.Fishing => fishing.RootElement.GetProperty("fish").EnumerateArray().Any(fish => Is(fish, "item", code)),
            ItemSourceKind.Farming => farming.RootElement.GetProperty("crops").EnumerateArray()
                .Any(crop => Is(crop, "id", source.Id) && Is(crop, "produce", code)),
            ItemSourceKind.Trader => traders.RootElement.GetProperty("profiles").EnumerateArray()
                .Any(profile => Is(profile, "id", source.Id) && Lists(profile, "entries", code)),
            // The server grants the shard for a cleared tier (ADR-120).
            ItemSourceKind.Rift => code == RiftRules.ShardItem && rift.RootElement.GetProperty("bands").GetArrayLength() > 0,
            _ => false,
        };

        ItemSources.All.SelectMany(entry => entry.Value.Where(source => !Gives(entry.Key, source)).Select(source => $"{entry.Key}: {source.Kind} {source.Id}"))
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void Line_NamesEverySourceInEitherLanguageAndNoNumber(string language)
    {
        // Initialize changes the language of the shared localizer, so the language is what has to be put back.
        string previous = GameText.Current.Language;
        try
        {
            _ = GameText.Initialize(language);
            foreach ((string code, ItemSource[] sources) in ItemSources.All)
            {
                string line = ItemSources.Line(code);
                foreach (ItemSource source in sources)
                {
                    string name = ItemSources.Name(in source);
                    name.Should().NotBe(source.NameKey, "{0} has no name for {1}", language, code).And.NotBe(source.Id);
                    line.Should().Contain(name);
                }

                line.Any(char.IsDigit).Should().BeFalse("a rate never reaches the player: {0}", line);
            }
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    [Fact]
    public void Tooltip_OfARawMaterialCarriesItsFoundLine()
    {
        SyncedItemCatalog items = new();
        uint ore = Id(items, "iron_ore");
        List<ItemTooltipLine> lines = [];

        ItemTooltipBuilder.Build(items, new ItemSlot(ore, 1), 0, 1, lines);

        lines.Select(static l => l.Text).Should().Contain(ItemSources.Line("iron_ore"));
    }

    [Fact]
    public void MissingIngredientRow_SaysWhereToFindIt()
    {
        SyncedItemCatalog items = new();
        CraftingModalWidget widget = new();

        widget.MissingSource(items, 0, Id(items, "iron_ore")).Should().Be(ItemSources.Line("iron_ore"));
        widget.MissingSource(items, 1, Id(items, "iron_ingot")).Should().Be(GameText.Get("found.smelted"));
        widget.MissingSource(items, 2, Id(items, "wood_plank")).Should().BeEmpty("a click shows its recipe instead");
    }

    private static uint Id(SyncedItemCatalog items, string code) => items.Rules.ItemCatalog.All.ToArray().First(i => i.Code == code).Id;

    private static JsonDocument Config(string name) => JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile(name + ".json")));

    private static IEnumerable<string> Codes(JsonElement recipe, string list) =>
        recipe.GetProperty(list).EnumerateArray().Select(static line => line.GetProperty("item").GetString()!);

    private static bool Is(JsonElement element, string property, string value) => element.GetProperty(property).GetString() == value;

    private static bool Lists(JsonElement element, string list, string code) =>
        element.TryGetProperty(list, out JsonElement entries) && entries.EnumerateArray().Any(entry => Is(entry, "item", code));
}
