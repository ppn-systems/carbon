// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Repair;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>
/// Per-rarity fee percents in <c>repair.json</c> (<c>blacksmithFee.rarityPercent</c>): which rarity reads which value and
/// the rejection of negative values, on the shared <c>RarityPercents</c> record (audit round 3, DUP-14). Forge fees scale
/// by item tier instead (ADR-024, prompt #19). Fees are worked out by hand from the shipped numbers.
/// </summary>
public sealed class RarityPercentsTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly string s_repairJson = ItemRules.ReadShippedDocument("repair.json");
    private static readonly string[] s_rarities = ["common", "uncommon", "rare", "epic", "legendary"];

    [Theory]
    [InlineData("\"uncommon\": 100", "\"uncommon\": 200", "iron_sword", 33L)] // iron sword is uncommon: its fee follows uncommon
    [InlineData("\"common\": 50", "\"common\": 999", "iron_sword", 17L)] // ... and ignores common
    [InlineData("\"common\": 50", "\"common\": 100", "wood_axe", 2L)] // wood axe is common: its fee follows common
    [InlineData("\"uncommon\": 100", "\"uncommon\": 999", "wood_axe", 1L)] // ... and ignores uncommon
    public void TryQuote_BlacksmithFee_UsesTheItemsRarityPercent(string find, string replace, string code, long expectedFee)
    {
        ArgumentNullException.ThrowIfNull(find);
        ArgumentNullException.ThrowIfNull(replace);
        ArgumentNullException.ThrowIfNull(code);
        RepairTable table = RepairCompiler.LoadFromJson(Replace(s_repairJson, find, replace), s_rules.ItemCatalog, s_rules.Enhancement);

        Quote(table, code).GoldFee.Should().Be(expectedFee);
    }

    [Fact]
    public void TryQuote_ShippedBlacksmithFee_PinsCommonAndUncommon()
    {
        Quote(s_rules.Repair, "iron_sword").GoldFee.Should().Be(17L);
        Quote(s_rules.Repair, "wood_axe").GoldFee.Should().Be(1L);
    }

    [Fact]
    public void ShippedBlacksmithFee_RarityPercent_NeverFallsWithRarity()
    {
        // A rarer item never repairs for a smaller share of its price (prompt #22 review).
        using JsonDocument doc = JsonDocument.Parse(s_repairJson);
        JsonElement rarity = doc.RootElement.GetProperty("blacksmithFee").GetProperty("rarityPercent");
        int[] percents = [.. s_rarities.Select(r => rarity.GetProperty(r).GetInt32())];

        percents.Should().BeInAscendingOrder("common <= uncommon <= rare <= epic <= legendary");
    }

    [Theory]
    [InlineData(ItemCategory.Weapon)]
    [InlineData(ItemCategory.Armor)]
    public void ShippedGear_MaxDurability_NeverFallsWithTier(ItemCategory category)
    {
        // Both the most and the least durable item of a tier are at least those of the tier below (prompt #22 review).
        IGrouping<int, ItemCatalogEntry>[] tiers = [.. s_rules.ItemCatalog.All.ToArray()
            .Where(i => i.Category == category && i.Tier >= 1 && i.MaxDurability > 0f)
            .GroupBy(i => i.Tier).OrderBy(g => g.Key)];
        for (int t = 1; t < tiers.Length; t++)
        {
            tiers[t].Max(i => i.MaxDurability).Should().BeGreaterThanOrEqualTo(tiers[t - 1].Max(i => i.MaxDurability), $"{category} tier {tiers[t].Key} max durability");
            tiers[t].Min(i => i.MaxDurability).Should().BeGreaterThanOrEqualTo(tiers[t - 1].Min(i => i.MaxDurability), $"{category} tier {tiers[t].Key} min durability");
        }
    }

    [Fact]
    public void LoadFromJson_NegativeRepairRarityPercent_IsRejected()
    {
        string json = Replace(s_repairJson, "\"legendary\": 400", "\"legendary\": -5");

        FluentActions.Invoking(() => RepairCompiler.LoadFromJson(json, s_rules.ItemCatalog, s_rules.Enhancement))
            .Should().Throw<InvalidDataException>().WithMessage("repair.json blacksmithFee values must not be negative.");
    }

    private static RepairQuote Quote(RepairTable table, string code)
    {
        s_rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? item).Should().BeTrue(code);
        ItemSlot halfWorn = new(item!.Id, 1, InstanceId: 7, Durability: item.MaxDurability / 2f);
        table.TryQuote(halfWorn, 5, RepairVenue.Blacksmith, out RepairQuote quote).Should().Be(RepairError.None);
        return quote;
    }

    private static string Replace(string json, string find, string replace)
    {
        json.Should().Contain(find);
        int at = json.IndexOf(find, StringComparison.Ordinal);
        return string.Concat(json.AsSpan(0, at), replace, json.AsSpan(at + find.Length));
    }
}
