// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using FluentAssertions;
using Xunit;
using Carbon.Items.Catalog.Tools;

namespace Carbon.Items.Tests;

/// <summary>Required levels on equippable items: equip gating, stat gating and the tier-to-level table.</summary>
public sealed class EquipmentLevelRequirementTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    // Tier -> required level (docs/progression.md). Starter-granted gear is deliberately level 1.
    private static readonly Dictionary<int, int> s_tierLevels = new() { [1] = 1, [2] = 8, [3] = 20, [4] = 35, [5] = 55, [6] = 75 };
    private static readonly HashSet<string> s_starterOverrides = ["iron_sword", "arcane_staff"];

    [Fact]
    public void TryEquip_BelowRequiredLevel_IsAllowedAfterLevelLockRemoval()
    {
        uint helmet = s_rules.ItemCatalog.ResolveId("iron_helmet");
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(9, new ItemSlot(helmet, 1, 0UL, 220f));

        PlayerInventoryLayout.TryMoveOrEquipSlot(s_rules, inv, 9, PlayerInventoryLayout.HeadSlot, 7).Should().BeTrue();
        inv.GetSlot(PlayerInventoryLayout.HeadSlot).ItemId.Should().Be(helmet);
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
    public void EquippedItem_GivesStatsRegardlessOfLevel()
    {
        uint helmet = s_rules.ItemCatalog.ResolveId("iron_helmet");
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(PlayerInventoryLayout.HeadSlot, new ItemSlot(helmet, 1, 0UL, 220f));

        GearStatBonus low = CharacterStatCalculator.SumGear(s_rules, inv, byte.MaxValue, 1);
        GearStatBonus high = CharacterStatCalculator.SumGear(s_rules, inv, byte.MaxValue, 8);

        low.Defense.Should().BeGreaterThan(0f);
        low.Should().Be(high);
    }

    [Fact]
    public void HeldWeapon_DealsDamageAndGivesBonusesRegardlessOfLevel()
    {
        uint cleaver = s_rules.ItemCatalog.ResolveId("demon_cleaver");
        ItemSlot slot = new(cleaver, 1, 0UL, 300f);
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(0, slot);

        ItemSlot atLevel1 = ToolUsagePolicy.GetWieldable(s_rules, in slot, 1);
        atLevel1.Should().Be(slot);
        ToolUsagePolicy.EvaluateCombatStrike(s_rules, in atLevel1).Damage.Should().BeGreaterThan(0f);
        CharacterStatCalculator.SumGear(s_rules, inv, 0, 1).CritChance.Should().Be(CharacterStatCalculator.SumGear(s_rules, inv, 0, 35).CritChance);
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
