// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Admin;
using Carbon.AI.Components;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Creatures;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A monster's blows are for players; whatever else has health is left as it is.</summary>
public sealed class PlayerDamageTests
{
    private const ulong Conn = 1UL;

    [Theory]
    [InlineData(60f)]
    [InlineData(20_000f)]
    public void ApplyMonsterHit_OnSomethingThatIsNoPlayer_IsRefusedAndChangesNothing(float damage)
    {
        // A monster is the thing at hand that has health and a network identity and is no player.
        (AuthoritativeWorld world, Entity monster) = EnterWithAMonster();
        world.Simulation.Entities.SetHealth(monster, new HealthComponent(5_000f, 10_000f));
        Vector2 stood = world.Simulation.Entities.GetTransform(monster).Position;

        bool landed = world.MonsterStrikes.ApplyMonsterHit(monster, monster, damage);

        landed.Should().BeFalse();
        world.Simulation.Entities.GetHealth(monster).Current.Should().Be(5_000f);
        world.StepFixedTick();
        Vector2.Distance(world.Simulation.Entities.GetTransform(monster).Position, stood).Should().BeLessThan(32f);
    }

    private static (AuthoritativeWorld World, Entity Monster) EnterWithAMonster()
    {
        CreatureContent creatures = TestCreatures.WithoutWanderers();
        AuthoritativeWorld world = TestWorld.Create(new TestSinks(), d => d with
        {
            Creatures = creatures,
            Entropy = TestGameplayEntropy.Create(4UL),
        });
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        world.TryEnterWorld(Conn, new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Bystander", 100UL, default, spawn.X, spawn.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch)).Status.Should().Be(OpStatus.Ok);
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
        hero!.IsGodMode = true;

        _ = world.Features.Admin.SubmitAdminActionAsync(new WorldAdminRequest(WorldAdminActionKind.SummonCreature, Conn, StringArg0: "wild_slime")).AsTask();
        world.StepFixedTick();
        ReadOnlySpan<int> slots = world.Simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
        slots.Length.Should().Be(1);
        return (world, world.Simulation.Entities.GetEntity(slots[0]));
    }
}
