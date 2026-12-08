// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Progression;
using FluentAssertions;
using Xunit;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Progression.Config;

namespace Carbon.Items.Tests;

/// <summary>Required levels on equippable items: equip gating, stat gating and the tier-to-level table.</summary>
public sealed class EquipmentLevelRequirementTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly ProgressionConfig s_progression = ProgressionConfig.LoadShippedDefaults();

    // Tier -> required level (docs/progression.md). Starter-granted gear is deliberately level 1.
    private static readonly Dictionary<int, int> s_tierLevels = new() { [1] = 1, [2] = 8, [3] = 20, [4] = 35, [5] = 55, [6] = 75 };
    private static readonly HashSet<string> s_starterOverrides = ["iron_sword", "arcane_staff"];

    [Fact]
    public void TryEquip_BelowRequiredLevel_IsRejected()
    {
        uint helmet = s_rules.ItemCatalog.ResolveId("iron_helmet");
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(9, new ItemSlot(helmet, 1, 0UL, 220f));

        PlayerInventoryLayout.TryMoveOrEquipSlot(s_rules, inv, 9, PlayerInventoryLayout.HeadSlot, 7).Should().BeFalse();
        _ = PlayerInventoryLayout.TryQuickMove(s_rules, inv, 9, 7, out int destination);
        destination.Should().NotBe(PlayerInventoryLayout.HeadSlot, "quick-move must not equip an under-levelled item");
        inv.GetSlot(PlayerInventoryLayout.HeadSlot).IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void TryEquip_AtRequiredLevel_Succeeds()
    {
        uint helmet = s_rules.ItemCatalog.ResolveId("iron_helmet");
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(9, new ItemSlot(helmet, 1, 0UL, 220f));

        PlayerInventoryLayout.TryMoveOrEquipSlot(s_rules, inv, 9, PlayerInventoryLayout.HeadSlot, 8).Should().BeTrue();
        inv.GetSlot(PlayerInventoryLayout.HeadSlot).ItemId.Should().Be(helmet);
    }

    [Fact]
    public void EquippedUnderLevelItem_GivesNoStats()
    {
        uint helmet = s_rules.ItemCatalog.ResolveId("iron_helmet");
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(PlayerInventoryLayout.HeadSlot, new ItemSlot(helmet, 1, 0UL, 220f));

        GearStatBonus under = CharacterStatCalculator.SumGear(s_rules, inv, byte.MaxValue, 7);
        GearStatBonus met = CharacterStatCalculator.SumGear(s_rules, inv, byte.MaxValue, 8);

        under.Should().Be(default(GearStatBonus), "the helmet is under-levelled");
        met.Defense.Should().BeGreaterThan(0f);
        CharacterStatCalculator.Compute(s_rules, s_progression, 7, inv, byte.MaxValue, null).Defense
            .Should().BeLessThan(CharacterStatCalculator.Compute(s_rules, s_progression, 8, inv, byte.MaxValue, null).Defense);
    }

    [Fact]
    public void HeldUnderLevelWeapon_DealsNoWeaponDamage_AndGivesNoGearBonuses()
    {
        uint cleaver = s_rules.ItemCatalog.ResolveId("demon_cleaver");
        ItemSlot slot = new(cleaver, 1, 0UL, 300f);
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(0, slot);

        ItemSlot atLevel1 = ToolUsagePolicy.GetWieldable(s_rules, in slot, 1);
        ItemSlot atLevel35 = ToolUsagePolicy.GetWieldable(s_rules, in slot, 35);

        atLevel1.IsEmpty.Should().BeTrue("a level-35 cleaver is bare hands at level 1");
        atLevel35.Should().Be(slot);
        ToolUsagePolicy.EvaluateCombatStrike(s_rules, in atLevel1).Damage
            .Should().BeLessThan(ToolUsagePolicy.EvaluateCombatStrike(s_rules, in atLevel35).Damage);
        CharacterStatCalculator.SumGear(s_rules, inv, 0, 1).Should().Be(default(GearStatBonus));
    }

    [Fact]
    public void Items_EveryEquippable_HasRequiredLevelMatchingTierTable()
    {
        int checkedCount = 0;
        foreach (ItemCatalogEntry item in s_rules.ItemCatalog.All)
        {
            if (item.EquipSlot == EquipmentSlotKind.None)
            {
                continue;
            }

            checkedCount++;
            int expected = s_starterOverrides.Contains(item.Code) ? 1 : s_tierLevels[item.Tier];
            item.RequiredLevel.Should().Be(expected, $"{item.Code} (tier {item.Tier}) follows the tier table");
        }

        checkedCount.Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void ItemCatalog_RequiredLevelOutOfRange_FailsFast(int requiredLevel)
    {
        ItemCatalogEntry bad = new() { Id = 1, Code = "bad_sword", Name = "Bad", Category = ItemCategory.Weapon, MaxStack = 1, RequiredLevel = requiredLevel };

        Action act = () => ItemCatalog.Create([bad]);

        act.Should().Throw<InvalidDataException>().WithMessage("*requiredLevel*");
    }
}
