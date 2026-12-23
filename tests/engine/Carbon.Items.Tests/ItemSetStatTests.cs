// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Sets;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>ADR-087 D2, D3, D4 and D6: what each set bonus does to the computed stats.</summary>
public sealed class ItemSetStatTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly ProgressionConfig s_config = ProgressionConfig.LoadShippedDefaults();

    // The same tables without any set.
    private static readonly ItemRules s_bare = new(
        s_rules.ItemCatalog, s_rules.RecipeCatalog, s_rules.Enhancement, s_rules.Repair, s_rules.Enchantments, s_rules.LuckyWheel);

    [Fact]
    public void Compute_Leather_FourPiecesRunThreePercentFaster()
    {
        (DerivedCharacterStats with, DerivedCharacterStats without) = Both(Wear("leather", 4));

        with.MoveSpeedMultiplier.Should().BeApproximately(without.MoveSpeedMultiplier + 0.03f, 1e-5f);
    }

    [Fact]
    public void Compute_Iron_AddsArmorAtTwoAndMaxHealthAtFour()
    {
        (DerivedCharacterStats two, DerivedCharacterStats twoBare) = Both(Wear("iron", 2));
        (DerivedCharacterStats four, DerivedCharacterStats fourBare) = Both(Wear("iron", 4));

        two.Defense.Should().BeApproximately(twoBare.Defense + (ArmorOf("iron", 2) * 0.04f), 1e-3f);
        two.MaxHealth.Should().Be(twoBare.MaxHealth);
        four.Defense.Should().BeApproximately(fourBare.Defense + (ArmorOf("iron", 4) * 0.04f), 1e-3f);
        four.MaxHealth.Should().BeApproximately(fourBare.MaxHealth * 1.035f, 1e-3f);
    }

    [Fact]
    public void Compute_Crystal_AddsManaAtTwoAndCritAtFour()
    {
        (DerivedCharacterStats two, DerivedCharacterStats twoBare) = Both(Wear("crystal", 2));
        (DerivedCharacterStats four, DerivedCharacterStats fourBare) = Both(Wear("crystal", 4));

        two.MaxMana.Should().BeApproximately(twoBare.MaxMana * 1.06f, 1e-3f);
        two.CritChance.Should().Be(twoBare.CritChance);
        four.CritChance.Should().BeApproximately(fourBare.CritChance + 0.02f, 1e-5f);
    }

    [Fact]
    public void Compute_Wildhide_AddsCritAtTwoAndMoveSpeedAtFour()
    {
        (DerivedCharacterStats two, DerivedCharacterStats twoBare) = Both(Wear("wildhide", 2));
        (DerivedCharacterStats four, DerivedCharacterStats fourBare) = Both(Wear("wildhide", 4));

        two.CritChance.Should().BeApproximately(twoBare.CritChance + 0.015f, 1e-5f);
        two.MoveSpeedMultiplier.Should().Be(twoBare.MoveSpeedMultiplier);
        four.MoveSpeedMultiplier.Should().BeApproximately(fourBare.MoveSpeedMultiplier + 0.05f, 1e-5f);
    }

    [Fact]
    public void Compute_Chitin_AddsArmor()
    {
        (DerivedCharacterStats two, DerivedCharacterStats twoBare) = Both(Wear("chitin", 2));

        two.Defense.Should().BeApproximately(twoBare.Defense + (ArmorOf("chitin", 2) * 0.03f), 1e-3f);
    }

    [Fact]
    public void Compute_Stormscale_AddsDamageAtTwoAndAttackSpeedAtFour()
    {
        (DerivedCharacterStats two, DerivedCharacterStats twoBare) = Both(Wear("stormscale", 2));
        (DerivedCharacterStats four, DerivedCharacterStats fourBare) = Both(Wear("stormscale", 4));

        two.DamageBonus.Should().BeApproximately(0.02f, 1e-6f);
        two.AttackSpeedMultiplier.Should().Be(twoBare.AttackSpeedMultiplier);
        four.AttackSpeedMultiplier.Should().BeApproximately(fourBare.AttackSpeedMultiplier + 0.025f, 1e-5f);
    }

    [Fact]
    public void Compute_ThreePieces_GiveOnlyTheFirstThreshold()
    {
        (DerivedCharacterStats three, DerivedCharacterStats bare) = Both(Wear("iron", 3));

        three.Defense.Should().BeGreaterThan(bare.Defense);
        three.MaxHealth.Should().Be(bare.MaxHealth);
    }

    [Fact]
    public void Compute_APieceBrokenByWear_NoLongerCounts()
    {
        InventoryContainer inventory = Wear("iron", 4);
        ItemSlot piece = inventory.GetSlot(PlayerInventoryLayout.HeadSlot) with { Durability = 0.5f };
        inventory.SetSlot(PlayerInventoryLayout.HeadSlot, DurabilityWear.Apply(s_rules, in piece, 5f).Slot);

        (DerivedCharacterStats with, DerivedCharacterStats without) = Both(inventory);

        with.MaxHealth.Should().Be(without.MaxHealth, "three pieces are left");
        with.Defense.Should().BeGreaterThan(without.Defense);
    }

    [Fact]
    public void Compute_BelowTheRequiredLevel_CountsAsThePiecesOwnStatsDo()
    {
        InventoryContainer inventory = Wear("iron", 4);
        DerivedCharacterStats low = CharacterStatCalculator.Compute(s_rules, s_config, 1, inventory, byte.MaxValue, null);
        DerivedCharacterStats high = CharacterStatCalculator.Compute(s_rules, s_config, ushort.MaxValue, inventory, byte.MaxValue, null);

        low.Should().Be(high, "ADR-080 retired equip level locks: the pieces' own stats count, so the bonus does too");
    }

    [Fact]
    public void Compute_Enhancement_RaisesThePiecesAndNotTheBonus()
    {
        InventoryContainer inventory = Wear("iron", 4, upgrade: 10);

        (DerivedCharacterStats with, DerivedCharacterStats without) = Both(inventory);

        with.MaxHealth.Should().BeApproximately(without.MaxHealth * 1.035f, 1e-2f);
        (with.Defense / without.Defense).Should().BeGreaterThan(1f);
        float armor = without.Defense - CharacterStatCalculator.Compute(s_bare, s_config, 1, new InventoryContainer(PlayerInventoryLayout.TotalCapacity), byte.MaxValue, null).Defense;
        (with.Defense - without.Defense).Should().BeApproximately(armor * 0.04f, 1e-2f);
    }

    [Fact]
    public void ShippedSets_ArmorWithTheBonusStaysBelowTheNextTierWithoutIt()
    {
        ItemSetDefinition[] sets = s_rules.ItemSets.All.ToArray();
        for (int i = 0; i + 1 < sets.Length; i++)
        {
            float percent = sets[i].Thresholds.Where(t => t.Stat == ItemSetStat.ArmorPercent).Sum(t => t.Value);
            float boosted = sets[i].ItemIds.Sum(s_rules.GetArmorDefense) * (1f + (percent * 0.01f));

            boosted.Should().BeLessThan(sets[i + 1].ItemIds.Sum(s_rules.GetArmorDefense), "ADR-087 D4: {0}", sets[i].Id);
        }
    }

    private static (DerivedCharacterStats With, DerivedCharacterStats Without) Both(InventoryContainer inventory) =>
        (CharacterStatCalculator.Compute(s_rules, s_config, ushort.MaxValue, inventory, byte.MaxValue, null),
         CharacterStatCalculator.Compute(s_bare, s_config, ushort.MaxValue, inventory, byte.MaxValue, null));

    private static float ArmorOf(string set, int pieces) => Members(set).Take(pieces).Sum(s_rules.GetArmorDefense);

    private static uint[] Members(string set) => [.. s_rules.ItemSets.All.ToArray().Single(s => s.Id == set).ItemIds];

    private static InventoryContainer Wear(string set, int pieces, byte upgrade = 0)
    {
        InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);
        foreach (uint id in Members(set).Take(pieces))
        {
            EquipmentSlotKind slot = s_rules.Items.TryGet(id, out ItemArchetype? def) ? def.EquipSlot : EquipmentSlotKind.None;
            inventory.SetSlot(PlayerInventoryLayout.HeadSlot + (slot - EquipmentSlotKind.Head), new ItemSlot(id, 1, 0, 100f, upgrade));
        }

        return inventory;
    }
}
