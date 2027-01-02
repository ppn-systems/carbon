// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Crafting;
using Carbon.App.Hud.Crafting.Recipes;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Controls.Text;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Rift;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The "Found" line of a raw material. The client writes it from its own list, because loot, fishing and trader tables
/// are server-only; these tests hold that list to the shipped config.
/// </summary>
[Collection(GameTextGroup.Name)]
public sealed class MaterialSourceTests
{
    private static readonly string[] s_dropLists = ["entries", "guaranteed"];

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
    public void EveryMaterialAMonsterDrops_NamesOneToThreeSources()
    {
        using JsonDocument items = Config("items");
        using JsonDocument monsters = Config("monsters");
        using JsonDocument loot = Config("loot");
        HashSet<string> tables = [.. monsters.RootElement.GetProperty("monsters").EnumerateArray().Select(static m => m.GetProperty("lootTableId").GetString()!)];
        HashSet<string> dropped =
        [
            .. from table in loot.RootElement.GetProperty("tables").EnumerateArray()
               where tables.Contains(table.GetProperty("id").GetString()!)
               from list in s_dropLists
               where table.TryGetProperty(list, out _)
               from entry in table.GetProperty(list).EnumerateArray()
               where entry.TryGetProperty("item", out _)
               select entry.GetProperty("item").GetString()!,
        ];
        string[] materials =
        [
            .. items.RootElement.GetProperty("items").EnumerateArray()
                .Where(item => Is(item, "category", "resource") && dropped.Contains(item.GetProperty("code").GetString()!))
                .Select(static item => item.GetProperty("code").GetString()!),
        ];

        materials.Length.Should().BeGreaterThan(26);
        materials.Where(static code => !ItemSources.All.TryGetValue(code, out ItemSource[]? sources) || sources.Length == 0 ||
                sources.Count(static source => source.Kind == ItemSourceKind.Monster) > 3)
            .Should().BeEmpty("a player must be able to learn what drops a material");
    }

    [Fact]
    public void RoughGem_NamesThreeOfTheSpeciesThatDropIt()
    {
        using JsonDocument monsters = Config("monsters");
        using JsonDocument loot = Config("loot");
        HashSet<string> tables =
        [
            .. loot.RootElement.GetProperty("tables").EnumerateArray()
                .Where(static table => Lists(table, "entries", "rough_gem") || Lists(table, "guaranteed", "rough_gem"))
                .Select(static table => table.GetProperty("id").GetString()!),
        ];
        HashSet<string> droppers =
        [
            .. monsters.RootElement.GetProperty("monsters").EnumerateArray()
                .Where(monster => tables.Contains(monster.GetProperty("lootTableId").GetString()!))
                .Select(static monster => monster.GetProperty("id").GetString()!),
        ];
        string[] named = [.. ItemSources.All["rough_gem"].Where(static source => source.Kind == ItemSourceKind.Monster).Select(static source => source.Id)];

        named.Should().HaveCount(3, "a rock that gives gems takes no monster off the list").And.OnlyContain(id => droppers.Contains(id));
    }

    [Fact]
    public void EverySourceNamed_GivesThatItemInTheShippedConfig()
    {
        using JsonDocument props = Config("props");
        using JsonDocument monsters = Config("monsters");
        using JsonDocument loot = Config("loot");
        using JsonDocument fishing = Config("fishing");
        using JsonDocument food = Config("food");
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
            ItemSourceKind.Fishing => fishing.RootElement.GetProperty("fish").EnumerateArray().Any(fish => Is(fish, "item", code)) ||
                fishing.RootElement.GetProperty("rubbish").GetProperty("items").EnumerateArray().Any(item => item.GetString() == code),
            ItemSourceKind.Farming => farming.RootElement.GetProperty("crops").EnumerateArray()
                .Any(crop => Is(crop, "id", source.Id) && Is(crop, "produce", code)),
            ItemSourceKind.Trader => traders.RootElement.GetProperty("profiles").EnumerateArray()
                .Any(profile => Is(profile, "id", source.Id) && Lists(profile, "entries", code)),
            // The server grants the shard for a cleared tier (ADR-120).
            ItemSourceKind.Rift => code == RiftRules.ShardItem && rift.RootElement.GetProperty("bands").GetArrayLength() > 0,
            ItemSourceKind.Spoilage => food.RootElement.EnumerateArray().Any(entry => Is(entry, "spoilsInto", code)),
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
        List<UiTextLine> lines = [];

        CardText.Build(items, new ItemSlot(ore, 1), 0, lines);

        lines.Select(static l => l.Text).Should().Contain(ItemSources.Line("iron_ore"));
    }

    [Fact]
    public void MissingIngredientRow_SaysWhereToFindIt()
    {
        SyncedItemCatalog items = new();
        IngredientSources widget = new();

        widget.Of(items, 0, Id(items, "iron_ore")).Should().Be(ItemSources.Line("iron_ore"));
        widget.Of(items, 1, Id(items, "iron_ingot")).Should().Be(GameText.Get("found.smelted"));
        widget.Of(items, 2, Id(items, "wood_plank")).Should().BeEmpty("a click shows its recipe instead");
        widget.Of(items, 3, Id(items, "rope")).Should().BeEmpty("it is twisted by hand, so the recipe comes before the monsters");
    }

    [Fact]
    public void AShortIngredientWithASource_GetsATallRow_AndTheRowsUnderItMoveDown()
    {
        SyncedItemCatalog items = new();
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        world.Items.Returns(items);
        CraftingRecipe recipe = new(
            1, [new RecipeIngredient(Id(items, "iron_ore"), 2), new RecipeIngredient(Id(items, "wood_plank"), 1)], new ItemSlot(Id(items, "iron_ingot"), 1));
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        IngredientRows rows = new();

        rows.Plan(world, new ItemSlot[PlayerInventoryLayout.TotalCapacity], recipe, quantity: 1);

        rows.Source(0).Should().Be(ItemSources.Line("iron_ore"));
        rows.Source(1).Should().BeEmpty("a click shows its recipe instead");
        rows.Rect(in layout, 0).Height.Should().Be(IngredientRows.TallHeight);
        rows.Rect(in layout, 1).Y.Should().BeGreaterThan(rows.Rect(in layout, 0).Bottom);
        rows.Rect(in layout, 1).Height.Should().Be(ItemRow.CompactHeight);
    }

    [Fact]
    public void WithMoreShortIngredientsThanFit_EveryRowStaysCompact()
    {
        SyncedItemCatalog items = new();
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        world.Items.Returns(items);
        RecipeIngredient ore = new(Id(items, "iron_ore"), 2);
        CraftingRecipe recipe = new(1, [.. Enumerable.Repeat(ore, CraftingModalLayout.MaxIngredientRows)], new ItemSlot(Id(items, "iron_ingot"), 1));
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        IngredientRows rows = new();

        rows.Plan(world, new ItemSlot[PlayerInventoryLayout.TotalCapacity], recipe, quantity: 1);

        rows.Rect(in layout, 1).Should().Be(CraftingModalLayout.GetIngredientRect(in layout, 1));
    }

    private static uint Id(SyncedItemCatalog items, string code) => items.Rules.ItemCatalog.All.ToArray().First(i => i.Code == code).Id;

    private static JsonDocument Config(string name) => JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile(name + ".json")));

    private static IEnumerable<string> Codes(JsonElement recipe, string list) =>
        recipe.GetProperty(list).EnumerateArray().Select(static line => line.GetProperty("item").GetString()!);

    private static bool Is(JsonElement element, string property, string value) => element.GetProperty(property).GetString() == value;

    private static bool Lists(JsonElement element, string list, string code) =>
        element.TryGetProperty(list, out JsonElement entries) && entries.EnumerateArray().Any(entry => Is(entry, "item", code));
}
