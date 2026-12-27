// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Progression.Characters;
using Carbon.Progression.Rewards;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>ADR-198: every gem kind reaches the place where its effect counts, set in a weapon and set in armour.</summary>
public sealed class GemReachTests
{
    private const string Weapon = "emberite_saber";
    private const string Armor = "chitin_cuirass";
    private const ulong Paid = 10_000UL;
    private const float Loss = 10f;

    public static TheoryData<GemKind, bool> EveryKindAndSide()
    {
        TheoryData<GemKind, bool> data = [];
        foreach (GemKind kind in Enum.GetValues<GemKind>())
        {
            data.Add(kind, true);
            data.Add(kind, false);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryKindAndSide))]
    public void AGem_ChangesTheNumberTheGameReads_ByItsValue(GemKind kind, bool inWeapon)
    {
        Gem gem = Gem.Of(kind, Gem.Levels);
        (GemStat stat, float value) = GemKit.Economy.ItemRules.Gems.GetEffect(gem, inWeapon);

        float with = Read(stat, Wearing(inWeapon ? [gem] : [], inWeapon ? [] : [gem]));
        float without = Read(stat, Wearing([], []));

        float expected = stat switch
        {
            GemStat.ArmorPercent => without * value * 0.01f,
            GemStat.PowerGainPercent or GemStat.PotentialGainPercent or GemStat.GoldGainPercent => Paid * value * 0.01f,
            GemStat.DurabilityLossPercent => Loss * value * 0.01f,
            GemStat.DamagePercent or GemStat.MaxHealthPercent or GemStat.MaxManaPercent or GemStat.AttackSpeedPercent or
                GemStat.CritChancePercent or GemStat.MoveSpeedPercent or GemStat.HealthRegenPercent => value * 0.01f,
            GemStat.StaminaRegenPercent or GemStat.ThornsPercent or GemStat.ExecuteDamagePercent or GemStat.BleedChancePercent or
                GemStat.StaminaCostPercent or GemStat.PoisonWardPercent or GemStat.BurnWardPercent or GemStat.FrostWardPercent => value,
            GemStat.None or _ => throw new InvalidOperationException("A gem without a stat."),
        };
        (with - without).Should().BeApproximately(expected, 1e-3f, "{0} raises {1}", gem.Kind, stat);
    }

    [Fact]
    public void AWeaponThatIsNotHeld_AddsNothing()
    {
        ItemRules rules = GemKit.Economy.ItemRules;
        InventoryContainer bag = GemKit.Bag((1, GemKit.Gear(Weapon, Gem.Of(GemKind.Citrine, 3), Gem.Of(GemKind.Citrine, 3))));

        rules.Gems.Sum(rules, bag, 0)[GemStat.PowerGainPercent].Should().Be(0f);
    }

    [Fact]
    public void RecoveryOfHealth_IsRaisedByTheGemsOfTheGear()
    {
        CharacterStatCalculator.SumGear(GemKit.Economy.ItemRules, Wearing([Gem.Of(GemKind.Jade, 3)], []), 0)
            .HealthRegenBonus.Should().BeGreaterThan(0f);
    }

    private static InventoryContainer Wearing(Gem[] weapon, Gem[] armor) =>
        GemKit.Bag((0, GemKit.Gear(Weapon, weapon)), (PlayerInventoryLayout.ChestSlot, GemKit.Gear(Armor, armor)));

    // Where each stat counts: the derived stats, the enchant profile, the kill payment or the wear of the weapon.
    private static float Read(GemStat stat, InventoryContainer bag)
    {
        ItemRules rules = GemKit.Economy.ItemRules;
        GearStatBonus gear = CharacterStatCalculator.SumGear(rules, bag, 0);
        EnchantProfile profile = EnchantProfile.Sum(rules, bag, 0);
        KillGains gains = default;
        gains.Follow(rules.Gems.Sum(rules, bag, 0));
        ItemSlot held = bag.GetSlot(0);
        return stat switch
        {
            GemStat.DamagePercent => gear.DamageBonus,
            GemStat.MaxHealthPercent => gear.MaxHealthBonus,
            GemStat.MaxManaPercent => gear.MaxManaBonus,
            GemStat.AttackSpeedPercent => gear.AttackSpeed,
            GemStat.CritChancePercent => gear.CritChance,
            GemStat.ArmorPercent => gear.Defense,
            GemStat.MoveSpeedPercent => gear.MoveSpeed,
            GemStat.HealthRegenPercent => gear.HealthRegenBonus,
            GemStat.StaminaRegenPercent => profile[EnchantEffect.StaminaRegenPercent],
            GemStat.ThornsPercent => profile[EnchantEffect.ThornsPercent],
            GemStat.ExecuteDamagePercent => profile[EnchantEffect.ExecuteDamagePercent],
            GemStat.BleedChancePercent => profile[EnchantEffect.BleedChancePercent],
            GemStat.StaminaCostPercent => profile[EnchantEffect.StaminaCostPercent],
            GemStat.PoisonWardPercent => profile[EnchantEffect.PoisonWardPercent],
            GemStat.BurnWardPercent => profile[EnchantEffect.BurnWardPercent],
            GemStat.FrostWardPercent => profile[EnchantEffect.FrostWardPercent],
            GemStat.PowerGainPercent => gains.Power(Paid),
            GemStat.PotentialGainPercent => gains.Potential(Paid),
            GemStat.GoldGainPercent => gains.Gold((long)Paid),
            GemStat.DurabilityLossPercent => Loss - (held.Durability - DurabilityWear.Apply(rules, in held, Loss).Slot.Durability),
            GemStat.None or _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, "A stat with nowhere to count."),
        };
    }
}
