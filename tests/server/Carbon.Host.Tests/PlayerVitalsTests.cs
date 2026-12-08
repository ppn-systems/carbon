// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class PlayerVitalsTests
{
    [Fact]
    public void TrySpendMana_AndRestore_EnforceBoundsAndDirtyFlag()
    {
        PlayerState state = CreatePlayer(maxMana: 50f, maxStamina: 80f);
        state.CurrentMana = 20f;
        state.IsStatsDirty = false;

        state.TrySpendMana(30f).Should().BeFalse();
        state.CurrentMana.Should().Be(20f);
        state.IsStatsDirty.Should().BeFalse();

        state.TrySpendMana(12f).Should().BeTrue();
        state.CurrentMana.Should().BeApproximately(8f, 0.001f);
        state.IsStatsDirty.Should().BeTrue();

        state.RestoreMana(100f).Should().BeTrue();
        state.CurrentMana.Should().Be(50f);
        state.RestoreMana(10f).Should().BeFalse("already at max mana");
    }

    [Fact]
    public void RefillClampAndGrowth_PreserveInvariants()
    {
        PlayerState state = CreatePlayer(maxMana: 60f, maxStamina: 90f);
        state.CurrentMana = 10f;
        state.CurrentStamina = 15f;

        state.ApplyVitalGrowth(previousMaxMana: 50f, previousMaxStamina: 70f);
        state.CurrentMana.Should().BeApproximately(20f, 0.001f);
        state.CurrentStamina.Should().BeApproximately(35f, 0.001f);

        state.CurrentMana = 120f;
        state.CurrentStamina = 150f;
        state.ClampVitalsToStats();
        state.CurrentMana.Should().Be(60f);
        state.CurrentStamina.Should().Be(90f);

        state.CurrentMana = 0f;
        state.CurrentStamina = 0f;
        state.RefillVitals();
        state.CurrentMana.Should().Be(60f);
        state.CurrentStamina.Should().Be(90f);
    }

    [Fact]
    public void IsInCombat_HonorsCombatWindow()
    {
        PlayerState state = CreatePlayer(maxMana: 80f, maxStamina: 100f);

        state.IsInCombat(currentTick: 100UL, tickRate: 30).Should().BeFalse("no combat tick recorded yet");

        state.LastCombatDamageTick = 100UL;
        state.IsInCombat(currentTick: 279UL, tickRate: 30).Should().BeTrue();
        state.IsInCombat(currentTick: 280UL, tickRate: 30).Should().BeFalse();
    }

    [Fact]
    public void HealthMath_ClampsHealDamageAndMaxChanges()
    {
        HealthComponent hp = HealthMath.Create(40f, 100f);
        HealthMath.Damage(in hp, 150f).Current.Should().Be(0f);
        HealthMath.Heal(in hp, 90f).Current.Should().Be(100f);
        HealthMath.AddMaxGrowth(in hp, 125f).Should().Be(new HealthComponent(65f, 125f));
        HealthMath.WithMax(in hp, 30f, preserveDead: false).Should().Be(new HealthComponent(30f, 30f));
        HealthMath.WithMax(in hp, 30f, preserveDead: true).Should().Be(new HealthComponent(0f, 30f));
    }

    private static PlayerState CreatePlayer(float maxMana, float maxStamina)
    {
        WorldSimulation sim = new();
        ConnectedPlayerSession session = new(1UL, Guid.NewGuid(), Guid.NewGuid(), "Hero", 10UL, 0, 0);
        CharacterRecord record = new(session.CharacterId, session.AccountId, "Hero", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
        return new PlayerState(session, sim.SpawnNetworkEntity(10UL, System.Numerics.Vector2.Zero, 7f), record, new InventoryContainer(4))
        {
            Stats = new DerivedCharacterStats(100f, maxMana, maxStamina, 2f, 1f, 1f),
        };
    }
}
