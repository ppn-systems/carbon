// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Combat.Components;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Items.Inventory;
using Carbon.Creatures;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;
using Carbon.Progression.Config;

namespace Carbon.Host.Tests;

/// <summary>ADR-021: server-side allocation, paid reset, budget refunds and monster hit resolution.</summary>
public sealed class CharacterProgressionServiceTests
{
    private static readonly ProgressionConfig s_config = ProgressionConfig.LoadShippedDefaults();
    private static readonly CreatureContent s_creatures = CreatureContent.LoadDefault();
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void TryAllocateAttribute_WithoutPotential_IsRejected()
    {
        Fixture f = new(potential: 0UL);

        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.Attack, 1).Should().Be(OpStatus.Conflict, "0 Potential cannot buy step 0");
        f.Player.Progression.GetTotalSpentAttributePoints().Should().Be(0);
        f.Dirty.Should().BeEmpty();
    }

    [Fact]
    public void TryAllocateAttribute_InsufficientPotentialForBatch_IsRejectedAfterSpendingAvailable()
    {
        // Attack step 0 = 600, step 1 = 600 + 220 + 16 = 836 -> 1,436 total, leaving 14 Potential.
        Fixture f = new(potential: 1_450UL);

        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.Attack, 2).Should().Be(OpStatus.Ok);
        f.Player.Progression.GetAttribute(PrimaryAttributeId.Attack).Should().Be(2);
        f.Player.Potential.Should().Be(14UL);
        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxHealth, 1).Should().Be(OpStatus.Conflict, "14 Potential is below MaxHealth step 0 cost (100)");
        f.Player.Stats.AttackMultiplier.Should().BeGreaterThan(1f, "Attack steps raise attack multiplier");
    }

    [Fact]
    public void TryAllocateAttribute_UnknownAttribute_IsInvalid()
    {
        Fixture f = new(potential: 500UL);
        f.Attributes.TryAllocate(f.Player, (PrimaryAttributeId)9, 1).Should().Be(OpStatus.Invalid);
    }

    [Fact]
    public void TryAllocateAttribute_MaxHealth_RaisesMaxHealthAndHealsTheDifference()
    {
        Fixture f = new(potential: 500UL);
        float before = f.Player.Stats.MaxHealth;
        HealthComponent hpBefore = f.Simulation.Entities.GetHealth(f.Player.Entity);

        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxHealth, 2).Should().Be(OpStatus.Ok);

        float gained = f.Player.Stats.MaxHealth - before;
        gained.Should().BeApproximately(2f * s_config.Attributes.MaxHealth.MaxHealth, 1e-3f);
        f.Simulation.Entities.GetHealth(f.Player.Entity).Current.Should().BeApproximately(hpBefore.Current + gained, 1e-3f);
        f.Dirty.Should().Contain(f.Player, "allocations persist through the progression blob");
    }

    [Fact]
    public void TryAllocateAttribute_MaxStamina_RaisesStaminaAndRespectsStepCap()
    {
        Fixture f = new(power: 200_000_000_000UL, potential: 100_000_000UL);
        float before = f.Player.Stats.MaxStamina;

        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxStamina, 20).Should().Be(OpStatus.Ok);
        f.Player.Stats.MaxStamina.Should().BeApproximately(before + (20f * s_config.Attributes.MaxStamina.MaxStamina), 1e-3f);
        f.Player.Progression.GetAttribute(PrimaryAttributeId.MaxStamina).Should().Be(20U);

        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxStamina, 1)
            .Should().Be(OpStatus.Conflict, "special attributes cannot exceed MaxSteps");
    }

    [Fact]
    public void TryAllocateAttribute_PowerRealmCap_BlocksUntilBreakthrough()
    {
        Fixture f = new(power: 100UL, potential: 10_000_000UL);

        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxStamina, 2).Should().Be(OpStatus.Ok);
        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxStamina, 1)
            .Should().Be(OpStatus.Conflict, "Tier 1 caps special attributes at 2 steps");

        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxHealth, 25).Should().Be(OpStatus.Ok);
        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxHealth, 1)
            .Should().Be(OpStatus.Conflict, "Tier 1 caps core attributes at 25 steps");

        f.Player.Power = 10_000UL;
        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxStamina, 2).Should().Be(OpStatus.Ok);
        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxHealth, 5).Should().Be(OpStatus.Ok);
    }

    [Fact]
    public void TryResetAttributes_WithoutAllocatedSteps_ReturnsConflict()
    {
        Fixture f = new(potential: 10_000UL);

        f.Attributes.TryReset(f.Player, out ulong refunded).Should().Be(OpStatus.Conflict);
        refunded.Should().Be(0UL);
        f.Player.Potential.Should().Be(10_000UL);
        f.Dirty.Should().BeEmpty();
    }

    [Fact]
    public void TryResetAttributes_Refunds100PercentPotentialClampsVitalsAndPreservesPowerAndSkills()
    {
        Fixture f = new(power: 50_000UL, potential: 50_000UL);
        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxHealth, 10).Should().Be(OpStatus.Ok);
        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxMana, 8).Should().Be(OpStatus.Ok);
        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.Attack, 5).Should().Be(OpStatus.Ok);
        f.Player.Progression.SetSkillRank(1, 3);
        f.Player.Progression.SetEquippedSkill(0, 1);
        f.Simulation.Entities.SetHealth(f.Player.Entity, new HealthComponent(f.Player.Stats.MaxHealth, f.Player.Stats.MaxHealth));
        f.Player.CurrentMana = f.Player.Stats.MaxMana;

        f.Attributes.TryReset(f.Player, out ulong refunded).Should().Be(OpStatus.Ok);

        f.Player.Potential.Should().Be(50_000UL, "100% of spent TN across all attributes is refunded");
        refunded.Should().BeGreaterThan(0UL);
        f.Player.Power.Should().Be(50_000UL, "Power (SM) and Power Realm are preserved");
        f.Player.Progression.GetTotalSpentAttributePoints().Should().Be(0);
        f.Player.Progression.GetSkillRank(1).Should().Be(3, "learned skill ranks are preserved");
        f.Player.Progression.GetEquippedSkill(0).Should().Be(1, "equipped skill bar slots are preserved");
        f.Simulation.Entities.GetHealth(f.Player.Entity).Current.Should().Be(f.Player.Stats.MaxHealth, "current HP clamps to base+gear MaxHealth");
        f.Player.CurrentMana.Should().Be(f.Player.Stats.MaxMana, "current MP clamps to base+gear MaxMana");
        f.WalletSyncs.Should().BeEmpty();
    }

    [Fact]
    public void ResolveMonsterDamageKind_CasterSpellAndBolt_AreMagicalOthersPhysical()
    {
        Fixture f = new();
        ushort shaman = Archetype("orc_shaman");
        ushort slime = Archetype("wild_slime");

        f.Incoming.KindOfMonsterBlow(shaman, AttackKind.Spell).Should().Be(DamageKind.Magical);
        f.Incoming.KindOfMonsterBlow(shaman, AttackKind.Projectile).Should().Be(DamageKind.Magical);
        f.Incoming.KindOfMonsterBlow(shaman, AttackKind.Melee).Should().Be(DamageKind.Physical);
        f.Incoming.KindOfMonsterBlow(Archetype("skeleton_archer"), AttackKind.Projectile).Should().Be(DamageKind.Physical, "arrows are physical");
        f.Incoming.KindOfMonsterBlow(slime, AttackKind.Leap).Should().Be(DamageKind.Physical);
    }

    [Fact]
    public void ResolveIncomingDamage_ManyHits_DodgesAtTheEvasionRateAndMitigatesTheRest()
    {
        Fixture f = new(potential: 100_000UL);
        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.Defense, 20).Should().Be(OpStatus.Ok);
        f.Player.Stats = f.Player.Stats with { Evasion = 100f };
        DerivedCharacterStats stats = f.Player.Stats;
        float chance = s_config.Mitigation.GetEvasionChance(in stats, 60);
        float expectedHit = s_config.Mitigation.Mitigate(500f, DamageKind.Physical, in stats, 60);
        chance.Should().BeGreaterThan(0.05f);

        int dodges = 0;
        const int Hits = 20_000;
        for (int i = 0; i < Hits; i++)
        {
            float dealt = f.Incoming.Resolve(f.Player, 500f, DamageKind.Physical, 60, out bool dodged);
            if (dodged)
            {
                dodges++;
                dealt.Should().Be(0f);
            }
            else
            {
                dealt.Should().Be(expectedHit);
            }
        }

        (dodges / (float)Hits).Should().BeApproximately(chance, 0.015f);
        expectedHit.Should().BeLessThan(500f);
    }

    [Fact]
    public void ResolveIncomingDamage_InvulnerablePlayer_AvoidsTheHit()
    {
        Fixture f = new();
        f.Simulation.Entities.SetComponent(f.Player.Entity, new CombatStateComponent(CrowdControlMask.Invulnerable));

        float dealt = f.Incoming.Resolve(f.Player, 80f, DamageKind.Physical, 10, out bool avoided);

        avoided.Should().BeTrue("monster hits on players go through CombatDamage.TryResolve too (audit DOM-1)");
        dealt.Should().Be(0f);
    }

    [Fact]
    public void ResolveIncomingDamage_SameNonce_IsDeterministic()
    {
        Fixture a = new();
        Fixture b = new();
        a.Player.Stats = a.Player.Stats with { Evasion = 0.25f };
        b.Player.Stats = b.Player.Stats with { Evasion = 0.25f };

        for (int i = 0; i < 200; i++)
        {
            float x = a.Incoming.Resolve(a.Player, 100f, DamageKind.Magical, 40, out bool dodgedA);
            float y = b.Incoming.Resolve(b.Player, 100f, DamageKind.Magical, 40, out bool dodgedB);
            dodgedA.Should().Be(dodgedB);
            x.Should().Be(y);
        }
    }

    [Fact]
    public void RecomputeDerivedStats_DeadPlayerLevelsUp_StaysAtZeroHealth()
    {
        // A dead player's arrow still in flight can kill a monster and level them up (ADR-031): that must not revive them.
        Fixture f = new(potential: 500UL);
        f.Player.IsDead = true;
        f.Simulation.Entities.SetHealth(f.Player.Entity, new HealthComponent(0f, f.Player.Stats.MaxHealth));
        (float Health, float Mana, float Stamina) previous = VitalPools.Capture(f.Player);
        f.Player.Progression.AddAttribute(PrimaryAttributeId.MaxHealth, 1);

        f.Derived.Recompute(f.Player);
        VitalPools.AddGrowth(f.Simulation, f.Player, previous);

        f.Simulation.Entities.GetHealth(f.Player.Entity).Current.Should().Be(0f, "only a respawn request brings a dead player back");
    }

    [Fact]
    public void RecomputeDerivedStats_ToolAndEmptyHotbarSlots_FindsTheHarvestTierOfTheHeldOne()
    {
        Fixture f = new();
        ItemArchetype? bestTool = null;
        foreach (ItemArchetype item in s_rules.Items.All)
        {
            if (item.Category == ItemCategory.Tool && (bestTool is null || item.HarvestTier > bestTool.HarvestTier))
            {
                bestTool = item;
            }
        }

        f.Player.Inventory.SetSlot(1, new ItemSlot(bestTool!.Id, 1));

        f.Derived.Recompute(f.Player, 1);
        f.Player.Session.SelectedHarvestTier.Should().Be(bestTool.HarvestTier);
        f.Player.Session.SelectedHotbarSlot.Should().Be(1);

        f.Derived.Recompute(f.Player, 0);
        f.Player.Session.SelectedHarvestTier.Should().Be(0);
    }

    private static ushort Archetype(string id) =>
        s_creatures.Catalog.GetDefinition(s_creatures.Catalog.GetIndex(id)).ArchetypeId;

    // Whirlwind (tier 1) asks 2,000 Power and 10,000 Potential for rank 1; Earthshatter (tier 3) five times as much.
    [Theory]
    [InlineData(1, 0, 2_000UL, 10_000UL, false, 1, OpStatus.Ok)]
    [InlineData(1, 0, 1_999UL, 10_000UL, false, 1, OpStatus.Forbidden)]
    [InlineData(1, 0, 2_000UL, 9_999UL, false, 1, OpStatus.Conflict)]
    [InlineData(1, 0, 1_999UL, 9_999UL, false, 1, OpStatus.Forbidden)]
    [InlineData(1, 0, 1UL, 0UL, true, 1, OpStatus.Ok)]
    [InlineData(1, 0, 2_000UL, 10_000UL, false, 2, OpStatus.Forbidden)]
    [InlineData(1, 1, 49_999UL, 100_000UL, false, 1, OpStatus.Forbidden)]
    [InlineData(1, 1, 50_000UL, 100_000UL, false, 1, OpStatus.Ok)]
    [InlineData(1, 1, 50_000UL, 100_000UL, false, 2, OpStatus.Ok)]
    [InlineData(1, 7, 800_000_000_000UL, 800_000_000_000UL, false, 1, OpStatus.Conflict)]
    [InlineData(1, 7, 1UL, 0UL, true, 1, OpStatus.Conflict)]
    [InlineData(4, 0, 9_999UL, 50_000UL, false, 1, OpStatus.Forbidden)]
    [InlineData(4, 0, 10_000UL, 49_999UL, false, 1, OpStatus.Conflict)]
    [InlineData(4, 0, 10_000UL, 50_000UL, false, 1, OpStatus.Ok)]
    [InlineData(999, 0, 10_000UL, 50_000UL, false, 1, OpStatus.Invalid)]
    public void TryStartSkillTraining_ForTheNextRank_AnswersAsTheTable(
        int skill, int rank, ulong power, ulong potential, bool creative, int race, OpStatus expected)
    {
        Fixture f = new(power: power, potential: potential);
        CharacterRecord record = f.Player.SourceCharacter;
        f.Player.SourceCharacter = record with
        {
            Look = new CharacterLook((ushort)race, 0, []),
            Flags = creative ? record.Flags | CharacterTraits.CreativeMode : record.Flags,
        };
        if (rank > 0)
        {
            f.Player.Progression.SetSkillRank((ushort)skill, (byte)rank);
        }

        f.Training.TryStartSkillTraining(f.Player, (ushort)skill, 1_000L).Should().Be(expected);

        f.Player.Progression.IsTrainingSkill.Should().Be(expected == OpStatus.Ok);
        ulong paid = expected != OpStatus.Ok || creative ? 0UL : (skill, rank) switch { (1, 0) => 10_000UL, (1, 1) => 100_000UL, _ => 50_000UL };
        f.Player.Potential.Should().Be(potential - paid);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void TryStartSkillTraining_WhileAnySkillIsInTraining_IsRefused(int skill)
    {
        Fixture f = new(power: 1_000_000UL, potential: 1_000_000UL);
        f.Training.TryStartSkillTraining(f.Player, 1, 1_000L).Should().Be(OpStatus.Ok);

        f.Training.TryStartSkillTraining(f.Player, (ushort)skill, 2_000L).Should().Be(OpStatus.Conflict);
    }

    private sealed class Fixture
    {
        public Fixture(ulong power = 100UL, ulong potential = 0UL, long gold = 0)
        {
            ConnectedPlayerSession session = new(9UL, Guid.NewGuid(), Guid.NewGuid(), "Tester", 900UL, 0, 0);
            CharacterRecord character = new(
                session.CharacterId, session.AccountId, "Tester", power, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch, Potential: potential);
            this.Player = new PlayerState(session, this.Simulation.SpawnNetworkEntity(900UL, Vector2.Zero, 7f), character, new InventoryContainer(PlayerInventoryLayout.TotalCapacity))
            {
                Power = power,
                Potential = potential,
                Wallet = new Wallet(900UL),
            };
            this.Player.Wallet.Restore(gold, 0L, 0UL);
            this.Simulation.Entities.SetHealth(this.Player.Entity, new HealthComponent(50f, 100f));
            WorldTables tables = TestTables.Of(s_rules);
            WorldTickClock clock = TestClock.At(7UL);
            this.Derived = new DerivedStats(this.Simulation, s_config, tables);
            this.Attributes = new AttributeAllocation(this.Simulation, this.Derived, this.Dirty.Add);
            this.Incoming = new IncomingDamage(this.Simulation, this.Derived, s_creatures.Catalog, clock, TestGameplayEntropy.Create(1UL));
            this.Training = new SkillTrainingService(this.Derived, tables, clock, this.Dirty.Add, this.WalletSyncs.Add, this.Attributes);
            this.Derived.Recompute(this.Player);
        }

        public WorldSimulation Simulation { get; } = new();

        public PlayerState Player { get; }

        public DerivedStats Derived { get; }

        public AttributeAllocation Attributes { get; }

        public IncomingDamage Incoming { get; }

        public SkillTrainingService Training { get; }

        public List<PlayerState> Dirty { get; } = [];

        public List<PlayerState> WalletSyncs { get; } = [];
    }
}
