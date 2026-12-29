// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>ADR-052: the health and mana lines of a worn piece grow with the level the piece asks for.</summary>
public sealed class EnchantItemLevelStatTests
{
    private const uint LevelEightHelmet = 17;

    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly ProgressionConfig s_config = ProgressionConfig.LoadShippedDefaults();

    [Theory]
    [InlineData((byte)13, 7.2f, 0f)] // Hale Heart, rank 5: 0.6 a level.
    [InlineData((byte)14, 0f, 10.8f)] // Arcane Lining, rank 5: 0.9 a level.
    public void Compute_ALineOfALevelEightPiece_AddsItsValueTimesTwelve(byte enchant, float health, float mana)
    {
        s_rules.Items.TryGet(LevelEightHelmet, out ItemArchetype? helmet).Should().BeTrue();
        helmet!.RequiredLevel.Should().Be(8);
        s_rules.Enchantments.TryGet(enchant, out EnchantDefinition definition).Should().BeTrue();
        _ = ItemEnchantments.None.TryAppend(new EnchantLine(definition.Id, definition.MaxRank), out ItemEnchantments lines);
        ItemSlot plain = new(LevelEightHelmet, 1, 0, 100f);

        DerivedCharacterStats with = Compute(plain with { Enchantments = lines });
        DerivedCharacterStats without = Compute(plain);

        with.MaxHealth.Should().BeApproximately(without.MaxHealth + health, 1e-3f);
        with.MaxMana.Should().BeApproximately(without.MaxMana + mana, 1e-3f);
    }

    private static DerivedCharacterStats Compute(ItemSlot head)
    {
        InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);
        inventory.SetSlot(PlayerInventoryLayout.HeadSlot, head);
        return CharacterStatCalculator.Compute(s_rules, s_config, inventory, byte.MaxValue, null);
    }
}
