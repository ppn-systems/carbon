// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Admin;
using Carbon.AI.Components;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Common;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Monsters that another monster called leave like any other when nobody is near.</summary>
public sealed class CalledMinionWorldTests
{
    private const ulong Conn = 3UL;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Minions_AfterThePlayersLeft_AreGone_AndAnOperatorsMonsterStays(bool summonerDies)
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
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        world.TryEnterWorld(Conn, new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Caller", 100UL, default, spawn.X, spawn.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
            Flags: CharacterTraits.StarterLoadoutGranted)).Status.Should().Be(OpStatus.Ok);
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
        hero!.IsGodMode = true;

        _ = world.SubmitAdminActionAsync(new WorldAdminRequest(WorldAdminActionKind.SummonCreature, Conn, StringArg0: "wild_slime")).AsTask();
        world.StepFixedTick();
        Entity summoner = Monsters(world)[0];

        // The attack that calls: what the combat system publishes on its first active tick.
        ushort profile = SummoningProfile(creatures);
        world.Simulation.PublishEvent(new AttackUtilityEvent(summoner, profile, 0f, 2));
        world.StepFixedTick();
        Monsters(world).Length.Should().Be(3);
        if (summonerDies)
        {
            world.Simulation.DespawnEntity(summoner);
        }

        ref Transform2D transform = ref world.Simulation.Entities.GetTransform(hero.Entity);
        transform.Position = spawn + new Vector2(creatures.Spawning.DespawnDistanceFromAnchor * 3f, 0f);
        for (ulong i = 0; i < creatures.Spawning.DespawnIdleTicks + (3UL * creatures.Spawning.ScanIntervalTicks) + 600UL; i++)
        {
            world.StepFixedTick();
        }

        Monsters(world).Should().BeEquivalentTo(summonerDies ? Array.Empty<Entity>() : [summoner]);
    }

    private static ushort SummoningProfile(CreatureContent creatures)
    {
        for (ushort id = 0; id < creatures.Catalog.AttackProfiles.Length; id++)
        {
            if (creatures.Catalog.TryGetAttackProfileDefinition(id, out AttackProfileDefinition? profile) &&
                profile!.SummonMonsterId == "wild_slime")
            {
                return id;
            }
        }

        throw new InvalidOperationException("no attack calls wild slimes");
    }

    private static Entity[] Monsters(AuthoritativeWorld world)
    {
        ReadOnlySpan<int> slots = world.Simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
        Entity[] found = new Entity[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            found[i] = world.Simulation.Entities.GetEntity(slots[i]);
        }

        return found;
    }
}
