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
using Carbon.Items.Enchanting;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Bonuses under a whole tick or a whole point still count, and life steal takes only what was there.</summary>
public sealed class SmallBonusWorldTests
{
    private const ulong Conn = 5UL;
    private const uint Sword = 3;

    [Fact]
    public void HeldAttack_AtTwoPercentAttackSpeed_LandsAtTheExactAverageInterval()
    {
        (AuthoritativeWorld world, PlayerState hero, Entity monster) = Enter();
        hero.Stats = hero.Stats with { AttackSpeedMultiplier = 1.02f };
        Vector2 stand = world.Simulation.Entities.GetTransform(monster).Position;

        // The button is held: the client sends again when its 0.35 s swing animation ends, sooner than the cooldown.
        int swings = 0;
        int first = 0;
        int last = 0;
        for (int tick = 0; tick < 3000; tick++)
        {
            if (tick % 11 == 0)
            {
                world.EnqueueAttackInput(Conn, 0UL, stand, 0).Should().Be(OpStatus.Ok);
            }

            if (Strikes(world, hero, monster, stand))
            {
                first = swings == 0 ? tick : first;
                last = tick;
                swings++;
            }
        }

        ((last - first) / (double)(swings - 1)).Should().BeApproximately(15d / 1.02d, 0.02d);
    }

    [Fact]
    public void ReleasedAttack_LandsAtMostTheOneAlreadyWaiting()
    {
        (AuthoritativeWorld world, PlayerState hero, Entity monster) = Enter();
        Vector2 stand = world.Simulation.Entities.GetTransform(monster).Position;
        _ = world.EnqueueAttackInput(Conn, 0UL, stand, 0);
        Strikes(world, hero, monster, stand).Should().BeTrue();
        _ = world.EnqueueAttackInput(Conn, 0UL, stand, 0);

        int later = 0;
        for (int tick = 0; tick < 90; tick++)
        {
            later += Strikes(world, hero, monster, stand) ? 1 : 0;
        }

        later.Should().Be(1);
    }

    [Fact]
    public void Thorns_UnderOnePointAHit_AddUpToWholePoints()
    {
        (AuthoritativeWorld world, PlayerState hero, Entity monster) = Enter();
        EnchantProfile thorns = default;
        thorns.Add(EnchantEffect.ThornsPercent, 0.5f);
        hero.SetEnchants(in thorns);
        hero.IsGodMode = false;
        float max = world.Simulation.Entities.GetHealth(monster).Max;

        float taken = 0f;
        for (int hit = 0; hit < 12; hit++)
        {
            SetHealth(world, hero.Entity, 100f);
            world.Damage.ApplyMonsterHit(monster, hero.Entity, 60f);
            taken += 100f - world.Simulation.Entities.GetHealth(hero.Entity).Current;
            float whole = MathF.Floor(taken * 0.005f);
            // The reflected point goes through the slime's armor like any hit, so a little less than the point arrives.
            (max - world.Simulation.Entities.GetHealth(monster).Current).Should().BeInRange(whole * 0.95f, whole);
        }

        world.Simulation.Entities.GetHealth(monster).Current.Should().BeLessThan(max - 2f);
    }

    [Fact]
    public void Lifesteal_OnAMonsterWithOneHealth_HealsFromThatOnePoint()
    {
        (AuthoritativeWorld world, PlayerState hero, Entity monster) = Enter();
        EnchantProfile thirst = default;
        thirst.Add(EnchantEffect.LifestealPercent, 3f);
        hero.SetEnchants(in thirst);
        SetHealth(world, hero.Entity, 50f);
        SetHealth(world, monster, 1f);
        Vector2 at = world.Simulation.Entities.GetTransform(hero.Entity).Position;

        world.Combat.ApplyMonsterHits(hero, at, Vector2.UnitX, [monster], 1000f, false, 0f, weaponStrike: true).Should().BeTrue();

        world.Simulation.Entities.GetHealth(hero.Entity).Current.Should().BeApproximately(50.03f, 0.001f);
    }

    // Runs one tick with the monster held in place and healed; true when a swing hurt it.
    private static bool Strikes(AuthoritativeWorld world, PlayerState hero, Entity monster, Vector2 stand)
    {
        world.Simulation.Entities.GetTransform(monster).Position = stand;
        float max = world.Simulation.Entities.GetHealth(monster).Max;
        SetHealth(world, monster, max);
        hero.RefillVitals();
        world.StepFixedTick();
        return world.Simulation.Entities.GetHealth(monster).Current < max;
    }

    private static void SetHealth(AuthoritativeWorld world, Entity entity, float current) =>
        world.Simulation.Entities.SetHealth(entity, new HealthComponent(current, world.Simulation.Entities.GetHealth(entity).Max));

    private static (AuthoritativeWorld World, PlayerState Hero, Entity Monster) Enter()
    {
        CreatureContent creatures = CreatureContent.LoadDefault();
        creatures.Spawning.BaseCellCap = 0; // nothing but what this test brings
        AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
        {
            WorldSeed = 1337UL,
            TileSize = 32f,
            Frequency = 0.0008f,
            TickRate = 30,
            ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
            CharacterStore = Substitute.For<ICharacterStore>(),
            OutboundSink = new NullOutboundSink(),
            Creatures = creatures,
            Entropy = TestGameplayEntropy.Create(4UL),
        });
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(Sword, 1, InstanceId: 1, Durability: 100_000f));
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        world.TryEnterWorld(Conn, new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Small", 100UL, default, spawn.X, spawn.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch,
            Flags: CharacterTraits.StarterLoadoutGranted)).Status.Should().Be(OpStatus.Ok);
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
        hero!.IsGodMode = true;

        _ = world.SubmitAdminActionAsync(new WorldAdminRequest(WorldAdminActionKind.SummonCreature, Conn, StringArg0: "wild_slime")).AsTask();
        world.StepFixedTick();
        ReadOnlySpan<int> slots = world.Simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
        slots.Length.Should().Be(1);
        Entity monster = world.Simulation.Entities.GetEntity(slots[0]);
        world.Simulation.Entities.GetTransform(monster).Position =
            world.Simulation.Entities.GetTransform(hero.Entity).Position + new Vector2(24f, 0f);
        world.Simulation.Entities.SetHealth(monster, new HealthComponent(10_000f, 10_000f));
        world.StepFixedTick();
        return (world, hero, monster);
    }
}
