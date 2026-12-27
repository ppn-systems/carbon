// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS.Components;
using Carbon.Survival.Components;
using Carbon.Survival.Config;
using Carbon.Survival.Events;
using Carbon.Survival.Food;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What the needs step publishes is read once, and nothing of it is left for the next tick.</summary>
public sealed class SurvivalEventsWorldTests
{
    private const ulong Conn = 77UL;

    [Fact]
    public void ADeathDuringTheReading_LeavesNoInterruptionForTheNextTick()
    {
        static string Config(string file) => File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, file));
        NeedsConfig needs = NeedsConfig.LoadFromJson(Config("needs.json"));
        AuthoritativeWorld world = TestWorld.Create(new TestSinks(), d => d with
        {
            Economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!),
            NeedsConfig = needs,
            FoodCatalog = FoodCatalog.LoadFromJson(Config("food.json"), needs.FoodMax),
            Time = new ManualClock(),
        });
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(world.Features.Tables.Items!.ResolveId("cooked_meat"), 3));
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), "Eater", 1, default, spawn.X, spawn.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), ManualClock.DefaultStart, NeedsFood: 10f);
        world.TryEnterWorld(Conn, record).Status.Should().Be(OpStatus.Ok);
        world.StepFixedTick();
        world.EnqueueAttackInput(Conn, 0UL, spawn + new Vector2(32f, 0f), 0).Should().Be(OpStatus.Ok);
        world.StepFixedTick();
        world.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
        state!.EatingSlot.Should().Be(0);

        // The next starvation pulse is due and takes the last of the health, so the death stops the meal.
        ref NeedsComponent body = ref world.Simulation.Entities.GetComponent<NeedsComponent>(state.Entity);
        body.Food = 0f;
        body.StarvationTimer = needs.StarvationDamageIntervalSeconds;
        float max = world.Simulation.Entities.GetHealth(state.Entity).Max;
        world.Simulation.Entities.SetHealth(state.Entity, new HealthComponent(0.01f, max));
        // The meal has seen this health, so that the eating step leaves it running into the death.
        ref EatingComponent meal = ref world.Simulation.Entities.GetComponent<EatingComponent>(state.Entity);
        meal = meal with { LastHealth = 0.01f };
        world.StepFixedTick();

        world.IsPlayerDead(Conn).Should().BeTrue();
        world.Simulation.Events.Read<MealInterruptedEvent>().Length.Should().Be(0);
        state.EatingSlot.Should().Be(-1);
    }
}
