// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;
using Carbon.Items.Catalog;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Progression.Characters;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>ADR-093 D5: each gem percentage adds to the same total as enchantments and set bonuses, under the existing caps.</summary>
public sealed class GemBonusTests
{
    private const ushort Level = 60;

    [Fact]
    public void WeaponGems_AddToTheSameDamageCritAndAttackSpeedTotals()
    {
        GearStatBonus plain = Gear(PlayerInventoryLayout.ChestSlot, GemKit.Gear("chitin_cuirass"), GemKit.Gear("emberite_saber"));
        GearStatBonus ruby = Gear(PlayerInventoryLayout.ChestSlot, GemKit.Gear("chitin_cuirass"), Saber(GemKind.Ruby));
        GearStatBonus topaz = Gear(PlayerInventoryLayout.ChestSlot, GemKit.Gear("chitin_cuirass"), Saber(GemKind.Topaz));
        GearStatBonus emerald = Gear(PlayerInventoryLayout.ChestSlot, GemKit.Gear("chitin_cuirass"), Saber(GemKind.Emerald));

        (ruby.DamageBonus - plain.DamageBonus).Should().BeApproximately(0.05f, 1e-5f, "two level III rubies are +5%, added, not compounded");
        (topaz.CritChance - plain.CritChance).Should().BeApproximately(0.03f, 1e-5f);
        (emerald.AttackSpeed - plain.AttackSpeed).Should().BeApproximately(0.04f, 1e-5f);
    }

    [Fact]
    public void ArmorGems_AddToHealthManaAndThePiecesOwnDefense()
    {
        static ItemSlot Chest(params Gem[] gems) => GemKit.Gear("chitin_cuirass", gems);
        GearStatBonus plain = Gear(PlayerInventoryLayout.ChestSlot, Chest(), GemKit.Gear("wood_sword"));
        GearStatBonus ruby = Gear(PlayerInventoryLayout.ChestSlot, Chest(Gem.Of(GemKind.Ruby, 3), Gem.Of(GemKind.Sapphire, 3)), GemKit.Gear("wood_sword"));
        GearStatBonus topaz = Gear(PlayerInventoryLayout.ChestSlot, Chest(Gem.Of(GemKind.Topaz, 3), Gem.Of(GemKind.Topaz, 3)), GemKit.Gear("wood_sword"));

        (ruby.MaxHealthBonus - plain.MaxHealthBonus).Should().BeApproximately(0.009f, 1e-5f);
        (ruby.MaxManaBonus - plain.MaxManaBonus).Should().BeApproximately(0.03f, 1e-5f);
        (topaz.Defense / plain.Defense).Should().BeApproximately(1.03f, 1e-4f, "one chest piece with no enchant or set bonus");
    }

    [Fact]
    public void HookGems_AddToTheEnchantProfile_AndTheStaminaCapHoldsOnTheSum()
    {
        InventoryContainer bag = GemKit.Bag((0, Saber(GemKind.Amethyst)));
        string[] armor = ["chitin_warhelm", "chitin_cuirass", "chitin_greaves", "chitin_sabatons"];
        for (int i = 0; i < armor.Length; i++)
        {
            bag.SetSlot(PlayerInventoryLayout.HeadSlot + i, GemKit.Gear(armor[i], Gem.Of(GemKind.Emerald, 3), Gem.Of(GemKind.Amethyst, 3)));
        }

        ItemRules rules = GemKit.Economy.ItemRules;
        InventoryContainer bare = GemKit.Bag((0, GemKit.Gear("emberite_saber")));
        for (int i = 0; i < armor.Length; i++)
        {
            bare.SetSlot(PlayerInventoryLayout.HeadSlot + i, GemKit.Gear(armor[i]));
        }

        EnchantProfile with = EnchantProfile.Sum(rules, bag, 0, Level);
        EnchantProfile without = EnchantProfile.Sum(rules, bare, 0, Level);

        (with[EnchantEffect.StaminaRegenPercent] - without[EnchantEffect.StaminaRegenPercent]).Should().BeApproximately(12f, 1e-4f);
        (with[EnchantEffect.ThornsPercent] - without[EnchantEffect.ThornsPercent]).Should().BeApproximately(4f, 1e-4f);
        (with[EnchantEffect.ExecuteDamagePercent] - without[EnchantEffect.ExecuteDamagePercent]).Should().BeApproximately(8f, 1e-4f);

        with.Add(EnchantEffect.StaminaRegenPercent, 25f);
        with.StaminaRegenScale.Should().Be(1f + EnchantProfile.MaxStaminaRegenBonus);
    }

    private static ItemSlot Saber(GemKind kind) => GemKit.Gear("emberite_saber", Gem.Of(kind, 3), Gem.Of(kind, 3));

    private static GearStatBonus Gear(int armorSlot, ItemSlot armor, ItemSlot weapon) =>
        CharacterStatCalculator.SumGear(GemKit.Economy.ItemRules, GemKit.Bag((0, weapon), (armorSlot, armor)), 0, Level);
}
