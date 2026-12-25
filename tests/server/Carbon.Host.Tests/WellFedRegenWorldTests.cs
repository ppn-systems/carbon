// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS.Components;
using Carbon.Survival.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The well-fed buff speeds up the health a wounded hero gets back in the world (ADR-029).</summary>
public sealed class WellFedRegenWorldTests
{
    private const ulong Fed = 71UL;
    private const ulong Hungry = 72UL;

    [Fact]
    public void StepFixedTick_WoundedWellFedHero_RegeneratesTheWellFedFactorMoreThanAHungryOne()
    {
        AuthoritativeWorld world = TestWorld.Create(new NullOutboundSink(), d => d with { Creatures = TestCreatures.WithoutWanderers() });
        PlayerState fed = Enter(world, Fed, "Fed", foodFraction: 1f);
        PlayerState hungry = Enter(world, Hungry, "Hungry", foodFraction: 0.2f);

        for (int tick = 0; tick < 300 && Health(world, hungry) == 10f; tick++)
        {
            world.StepFixedTick();
        }

        StatusEffectCatalog.LoadShippedDefaults().TryGetByKey("well_fed", out StatusEffectDefinition wellFed).Should().BeTrue();
        wellFed.Derived.Should().Be(StatusDerivation.WellFed);
        float plain = Health(world, hungry) - 10f;
        plain.Should().BePositive();
        (Health(world, fed) - 10f).Should().BeApproximately(plain * wellFed.HealthRegenMultiplier, 0.001f);
    }

    private static float Health(AuthoritativeWorld world, PlayerState state) => world.Simulation.Entities.GetHealth(state.Entity).Current;

    private static PlayerState Enter(AuthoritativeWorld world, ulong connection, string name, float foodFraction)
    {
        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), name, 1UL, default, 0f, 0f, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch);
        world.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);
        world.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
        ref NeedsComponent needs = ref world.Simulation.Entities.GetComponent<NeedsComponent>(state!.Entity);
        needs.Food = needs.FoodMax * foodFraction;
        float max = world.Simulation.Entities.GetHealth(state.Entity).Max;
        world.Simulation.Entities.SetHealth(state.Entity, new HealthComponent(10f, max));
        return state;
    }
}
