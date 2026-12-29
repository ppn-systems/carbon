// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Growth;
using Carbon.Progression.Config;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-021: attributes bought with Potential, their caps and the refund of them.</summary>
public sealed class AttributeAllocationTests
{
    private static readonly ProgressionConfig s_config = ProgressionConfig.LoadShippedDefaults();

    [Fact]
    public void TryAllocate_WithoutPotential_IsRejected()
    {
        ProgressionFixture f = new(potential: 0UL);

        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.Attack, 1).Should().Be(OpStatus.Conflict, "0 Potential cannot buy step 0");
        f.Player.Progression.GetTotalSpentAttributePoints().Should().Be(0);
        f.Dirty.Should().BeEmpty();
    }

    [Fact]
    public void TryAllocate_InsufficientPotentialForBatch_IsRejectedAfterSpendingAvailable()
    {
        // Attack step 0 = 600, step 1 = 600 + 220 + 16 = 836 -> 1,436 total, leaving 14 Potential.
        ProgressionFixture f = new(potential: 1_450UL);

        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.Attack, 2).Should().Be(OpStatus.Ok);
        f.Player.Progression.GetAttribute(PrimaryAttributeId.Attack).Should().Be(2);
        f.Player.Potential.Should().Be(14UL);
        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxHealth, 1).Should().Be(OpStatus.Conflict, "14 Potential is below MaxHealth step 0 cost (100)");
        f.Player.Stats.AttackMultiplier.Should().BeGreaterThan(1f, "Attack steps raise attack multiplier");
    }

    [Fact]
    public void TryAllocate_UnknownAttribute_IsInvalid()
    {
        ProgressionFixture f = new(potential: 500UL);
        f.Attributes.TryAllocate(f.Player, (PrimaryAttributeId)9, 1).Should().Be(OpStatus.Invalid);
    }

    [Fact]
    public void TryAllocate_MaxHealth_RaisesMaxHealthAndHealsTheDifference()
    {
        ProgressionFixture f = new(potential: 500UL);
        float before = f.Player.Stats.MaxHealth;
        HealthComponent hpBefore = f.Simulation.Entities.GetHealth(f.Player.Entity);

        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxHealth, 2).Should().Be(OpStatus.Ok);

        float gained = f.Player.Stats.MaxHealth - before;
        gained.Should().BeApproximately(2f * s_config.Attributes.MaxHealth.MaxHealth, 1e-3f);
        f.Simulation.Entities.GetHealth(f.Player.Entity).Current.Should().BeApproximately(hpBefore.Current + gained, 1e-3f);
        f.Dirty.Should().Contain(f.Player, "allocations persist through the progression blob");
    }

    [Fact]
    public void TryAllocate_MaxStamina_RaisesStaminaAndRespectsStepCap()
    {
        ProgressionFixture f = new(power: 200_000_000_000UL, potential: 100_000_000UL);
        float before = f.Player.Stats.MaxStamina;

        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxStamina, 20).Should().Be(OpStatus.Ok);
        f.Player.Stats.MaxStamina.Should().BeApproximately(before + (20f * s_config.Attributes.MaxStamina.MaxStamina), 1e-3f);
        f.Player.Progression.GetAttribute(PrimaryAttributeId.MaxStamina).Should().Be(20U);

        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.MaxStamina, 1)
            .Should().Be(OpStatus.Conflict, "special attributes cannot exceed MaxSteps");
    }

    [Fact]
    public void TryAllocate_PowerRealmCap_BlocksUntilBreakthrough()
    {
        ProgressionFixture f = new(power: 100UL, potential: 10_000_000UL);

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
    public void TryReset_WithoutAllocatedSteps_ReturnsConflict()
    {
        ProgressionFixture f = new(potential: 10_000UL);

        f.Attributes.TryReset(f.Player, out ulong refunded).Should().Be(OpStatus.Conflict);
        refunded.Should().Be(0UL);
        f.Player.Potential.Should().Be(10_000UL);
        f.Dirty.Should().BeEmpty();
    }

    [Fact]
    public void TryReset_Refunds100PercentPotentialClampsVitalsAndPreservesPowerAndSkills()
    {
        ProgressionFixture f = new(power: 50_000UL, potential: 50_000UL);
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
}
