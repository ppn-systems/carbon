// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Linq;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sets;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>ADR-087 D1, D2 (as amended by ADR-098) and D5: <c>item_sets.json</c> loads the six sets and rejects bad documents.</summary>
public sealed class ItemSetCatalogTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void LoadShippedDefaults_HoldsTheSixSetsWithBothThresholds()
    {
        ItemSetDefinition[] sets = s_rules.ItemSets.All.ToArray();

        sets.Select(s => s.Id).Should().Equal("leather", "iron", "crystal", "wildhide", "chitin", "stormscale");
        sets.Should().OnlyContain(s => s.ItemIds.Length == 4);
        sets.SelectMany(s => s.Thresholds).Select(t => (t.Pieces, t.Stat, t.Value)).Should().Equal(
            (2, ItemSetStat.StaminaRegenPercent, 5f), (4, ItemSetStat.MoveSpeedPercent, 3f),
            (2, ItemSetStat.ArmorPercent, 4f), (4, ItemSetStat.MaxHealthPercent, 3.5f),
            (2, ItemSetStat.MaxManaPercent, 6f), (4, ItemSetStat.CritChancePercent, 2f),
            (2, ItemSetStat.CritChancePercent, 1.5f), (4, ItemSetStat.MoveSpeedPercent, 5f),
            (2, ItemSetStat.ArmorPercent, 3f), (4, ItemSetStat.ThornsPercent, 4f),
            (2, ItemSetStat.DamagePercent, 2f), (4, ItemSetStat.AttackSpeedPercent, 2.5f));
    }

    [Theory]
    [InlineData("\"leather_cap\",\"no_such_item\"", "unknown item")]
    [InlineData("\"leather_cap\",\"iron_sword\"", "is not armor")]
    [InlineData("\"leather_cap\",\"iron_helmet\"", "two members for the Head slot")]
    [InlineData("\"leather_cap\"", "at least two members")]
    public void LoadFromJson_BadMembers_IsRejected(string members, string reason)
    {
        string json = "{\"version\":1,\"sets\":[" + Set("a", members) + "]}";

        FluentActions.Invoking(() => ItemSetCatalog.LoadFromJson(json, s_rules.ItemCatalog))
            .Should().Throw<InvalidDataException>().WithMessage("*" + reason + "*");
    }

    [Fact]
    public void LoadFromJson_ItemInTwoSets_IsRejected()
    {
        string json = "{\"version\":1,\"sets\":[" + Set("a", "\"leather_cap\",\"leather_tunic\"") + "," +
            Set("b", "\"leather_cap\",\"leather_boots\"") + "]}";

        FluentActions.Invoking(() => ItemSetCatalog.LoadFromJson(json, s_rules.ItemCatalog))
            .Should().Throw<InvalidDataException>().WithMessage("*another set*");
    }

    [Theory]
    [InlineData("{\"pieces\":3,\"stat\":\"armorPercent\",\"value\":1}")]
    [InlineData("{\"pieces\":1,\"stat\":\"armorPercent\",\"value\":1}")]
    [InlineData("{\"pieces\":2,\"stat\":\"none\",\"value\":1}")]
    [InlineData("{\"pieces\":2,\"stat\":\"armorPercent\",\"value\":0}")]
    [InlineData("{\"pieces\":2,\"stat\":\"luckPercent\",\"value\":1}")]
    public void LoadFromJson_BadBonus_IsRejected(string bonus)
    {
        string json = "{\"version\":1,\"sets\":[{\"id\":\"a\",\"name\":\"A\",\"members\":[\"leather_cap\",\"leather_tunic\"],\"bonuses\":[" + bonus + "]}]}";

        FluentActions.Invoking(() => ItemSetCatalog.LoadFromJson(json, s_rules.ItemCatalog)).Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void EnchantProfile_LeatherAndChitin_ReachTheStaminaRegenAndThornsHooks()
    {
        EnchantProfile leather = EnchantProfile.Sum(s_rules, Wear("leather_cap", "leather_tunic"), byte.MaxValue, 1);
        EnchantProfile chitin = EnchantProfile.Sum(s_rules, Wear("chitin_warhelm", "chitin_cuirass", "chitin_greaves", "chitin_sabatons"), byte.MaxValue, 1);

        leather.StaminaRegenScale.Should().BeApproximately(1.05f, 1e-6f);
        chitin[EnchantEffect.ThornsPercent].Should().Be(4f);
        chitin.StaminaRegenScale.Should().Be(1f);
    }

    [Fact]
    public void EvaluateCombatStrike_SetDamage_AddsToTheWeaponsOwnDamage()
    {
        ItemSlot sword = new(s_rules.ItemCatalog.ResolveId("iron_sword"), 1, 0, 200f);
        float plain = ToolUsagePolicy.EvaluateCombatStrike(s_rules, in sword).Damage;

        ToolUsagePolicy.EvaluateCombatStrike(s_rules, in sword, 0.03f).Damage.Should().BeApproximately(plain * 1.03f, 1e-3f);
    }

    private static string Set(string id, string members) =>
        "{\"id\":\"" + id + "\",\"name\":\"A\",\"members\":[" + members + "],\"bonuses\":[{\"pieces\":2,\"stat\":\"armorPercent\",\"value\":1}]}";

    private static InventoryContainer Wear(params string[] codes)
    {
        InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < codes.Length; i++)
        {
            inventory.SetSlot(PlayerInventoryLayout.HeadSlot + i, new ItemSlot(s_rules.ItemCatalog.ResolveId(codes[i]), 1, 0, 100f));
        }

        return inventory;
    }
}
