// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Common;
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
        RepairTable table = RepairTable.LoadFromJson(Replace(s_repairJson, find, replace), s_rules.ItemCatalog, s_rules.Enhancement);

        Quote(table, code).GoldFee.Should().Be(expectedFee);
    }

    [Fact]
    public void TryQuote_ShippedBlacksmithFee_PinsCommonAndUncommon()
    {
        Quote(s_rules.Repair, "iron_sword").GoldFee.Should().Be(17L);
        Quote(s_rules.Repair, "wood_axe").GoldFee.Should().Be(1L);
    }

    [Fact]
    public void LoadFromJson_NegativeRepairRarityPercent_IsRejected()
    {
        string json = Replace(s_repairJson, "\"legendary\": 400", "\"legendary\": -5");

        FluentActions.Invoking(() => RepairTable.LoadFromJson(json, s_rules.ItemCatalog, s_rules.Enhancement))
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
