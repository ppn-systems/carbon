// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Survival.Food;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class SyncedFoodCatalogTests
{
    private static readonly FoodDefinition s_rawMeat = new()
    {
        ItemId = "raw_meat",
        Nutrition = 25f,
        Quality = FoodQuality.Raw,
        EatSeconds = 4f,
        SpoilSeconds = 1200f,
        SpoilsInto = "rotten_food",
    };

    private static readonly FoodDefinition s_bread = new()
    {
        ItemId = "bread",
        Nutrition = 35f,
        Quality = FoodQuality.Simple,
        EatSeconds = 3f,
    };

    [Fact]
    public void FormatTooltip_PerishableStack_ShowsNutritionAndRemainingTime()
    {
        SyncedFoodCatalog.FormatTooltip(s_rawMeat, 690f).Should().Be("+25 food  Spoils in 12m");
        SyncedFoodCatalog.FormatTooltip(s_rawMeat, 0f).Should().Be("+25 food  Spoils in 20m", "an unstamped stack shows the full spoil time");
    }

    [Fact]
    public void FormatTooltip_NonPerishableFood_ShowsOnlyNutrition() =>
        SyncedFoodCatalog.FormatTooltip(s_bread, 0f).Should().Be("+35 food");

    [Theory]
    [InlineData(45f, "45s")]
    [InlineData(61f, "2m")]
    [InlineData(3900f, "1h 05m")]
    public void FormatDuration_PicksTheLargestUnit(float seconds, string expected) =>
        SyncedFoodCatalog.FormatDuration(seconds).Should().Be(expected);

    [Fact]
    public void ApplyAndTryGet_ValidAndInvalidDocuments_KeepsLastGoodCatalog()
    {
        string configDir = FindConfigDirectory();
        ConfigCatalog valid = new(1, [
            Entry(SyncedFoodCatalog.DocumentName, Path.Combine(configDir, "food.json")),
            Entry(SyncedItemCatalog.DocumentName, Path.Combine(configDir, "items.json")),
            Entry(SyncedItemCatalog.RecipesDocumentName, Path.Combine(configDir, "recipes.json")),
            Entry(SyncedItemCatalog.EnhancementDocumentName, Path.Combine(configDir, "enhancement.json")),
            Entry(SyncedItemCatalog.RepairDocumentName, Path.Combine(configDir, "repair.json")),
        ]);

        SyncedItemCatalog items = new();
        SyncedFoodCatalog synced = new();
        items.Apply(valid).Should().BeTrue();
        synced.Apply(valid).Should().BeTrue();
        FoodCatalog? first = synced.Current;
        first.Should().NotBeNull();
        new SyncedFoodCatalog().Current.Should().BeNull("synced food catalogs are per-session instances");

        uint breadId = items.Current!.ResolveId("bread");
        synced.TryGet(items, breadId, out FoodDefinition? bread).Should().BeTrue();
        bread!.Nutrition.Should().Be(35f);

        byte[] badJson = "{"u8.ToArray();
        ConfigCatalog invalid = new(2, [new ConfigCatalogEntry(SyncedFoodCatalog.DocumentName, ConfigContentHash.Compute(badJson), 2, badJson)]);
        synced.Apply(invalid).Should().BeFalse();
        synced.Apply(new ConfigCatalog(3, [])).Should().BeFalse();
        synced.Current.Should().BeSameAs(first);
    }

    private static ConfigCatalogEntry Entry(string documentName, string filePath)
    {
        byte[] utf8 = File.ReadAllBytes(filePath);
        return new ConfigCatalogEntry(documentName, ConfigContentHash.Compute(utf8), 1, utf8);
    }

    private static string FindConfigDirectory()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Carbon.slnx")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(
            dir?.FullName ?? throw new DirectoryNotFoundException("Carbon.slnx not found above the test output directory."),
            "resources",
            "config");
    }
}
