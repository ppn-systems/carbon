// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Contracts.Entities.Presence;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Progression.Actors;

namespace Carbon.Progression.Tests;

public sealed class MonsterEquipmentPolicyTests
{
    [Fact]
    public void Roll_DeathKnight_ScalesSwordAndArmorWithStrength()
    {
        ItemCatalog catalog = ItemCatalog.LoadFromJson(File.ReadAllText(RepositoryPaths.ConfigFile("items.json")));

        bool sawLowSword = false;
        bool sawHighIronOrCrystal = false;
        for (ulong seed = 1; seed <= 25; seed++)
        {
            DeterministicRandom lowRng = new(seed);
            MonsterEquipmentLoadout low = MonsterEquipmentPolicy.Roll(WorldActorCatalog.DeathKnight, level: 3, MonsterRank.Normal, isNight: false, catalog, ref lowRng);
            low.WeaponId.Should().BeOneOf(MonsterEquipmentPolicy.WoodSword, MonsterEquipmentPolicy.CopperSword);
            if (low.WeaponId == MonsterEquipmentPolicy.WoodSword)
            {
                sawLowSword = true;
            }

            DeterministicRandom highRng = new(seed);
            MonsterEquipmentLoadout high = MonsterEquipmentPolicy.Roll(WorldActorCatalog.DeathKnight, level: 25, MonsterRank.Champion, isNight: true, catalog, ref highRng);
            high.WeaponId.Should().BeOneOf(MonsterEquipmentPolicy.CopperSword, (ushort)StarterGameCatalog.IronSword);
            high.BonusDamage.Should().BeGreaterThan(0f);
            high.BonusDefense.Should().BeGreaterThan(0f);
            if (high.WeaponId == StarterGameCatalog.IronSword &&
                (high.HeadId is (ushort)StarterGameCatalog.IronHelmet or (ushort)StarterGameCatalog.CrystalCrown ||
                 high.ChestId is (ushort)StarterGameCatalog.IronChestplate or (ushort)StarterGameCatalog.CrystalRobe))
            {
                sawHighIronOrCrystal = true;
            }
        }

        sawLowSword.Should().BeTrue("low-level Death Knights should frequently carry starter swords");
        sawHighIronOrCrystal.Should().BeTrue("high-strength Death Knights should upgrade to iron/crystal gear");
    }

    [Fact]
    public void Roll_NonHumanoidMonster_EquipsNothing()
    {
        ItemCatalog catalog = ItemCatalog.LoadFromJson(File.ReadAllText(RepositoryPaths.ConfigFile("items.json")));
        DeterministicRandom rng = new(99UL);

        MonsterEquipmentLoadout slime = MonsterEquipmentPolicy.Roll(WorldActorCatalog.WildSlime, level: 20, MonsterRank.Elite, isNight: true, catalog, ref rng);
        slime.HasAny.Should().BeFalse();
        MonsterEquipmentPolicy.EquippedItemDropChance.Should().BeLessThanOrEqualTo(0.005f, "monster equipment drops must stay extremely rare");
    }
}
