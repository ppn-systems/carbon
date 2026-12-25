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
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The health a rally gives back reaches the players who watch, though the ally did nothing else.</summary>
public sealed class RallyHealWorldTests
{
    private const ulong Conn = 3UL;

    [Fact]
    public void Rally_HealsAStillAlly_TheWatcherIsSentItsHealth()
    {
        AuthoritativeWorldMultiplayerTests.RecordingOutboundSink sink = new();
        AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
        {
            WorldSeed = 1337UL,
            TileSize = 32f,
            Frequency = 0.0008f,
            TickRate = 30,
            ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
            CharacterStore = Substitute.For<ICharacterStore>(),
            OutboundSink = sink,
            Creatures = TestCreatures.WithoutWanderers(),
            Entropy = TestGameplayEntropy.Create(4UL),
            Time = new ManualClock(),
        });
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        world.TryEnterWorld(Conn, new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Watcher", 100UL, default, spawn.X, spawn.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
            Flags: CharacterTraits.StarterLoadoutGranted)).Status.Should().Be(OpStatus.Ok);
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
        hero!.IsGodMode = true;

        Entity knight = Summon(world, "death_knight");
        Entity ally = Summon(world, "wild_slime");

        // The ally neither sees the watcher nor walks, so only the rally can change what is sent about it.
        ref AiBrainComponent brain = ref world.Simulation.Entities.GetComponent<AiBrainComponent>(ally);
        brain = brain with { AggroRadius = 0f, MoveSpeed = 0f, PatrolRadius = 0f, TargetEntity = Entity.Null, State = AiState.Idle };
        float max = world.Simulation.Entities.GetHealth(ally).Max;
        world.Simulation.Entities.SetHealth(ally, new HealthComponent(max / 2f, max));
        world.Simulation.MarkDirty(ally, EntityDirtyMask.Health);
        ulong id = world.Simulation.Entities.GetComponent<NetworkIdentity>(ally).NetworkId;
        world.StepFixedTick();
        world.StepFixedTick();

        world.Simulation.PublishEvent(new AttackUtilityEvent(knight, 0, 0f, 0));
        world.StepFixedTick();
        world.StepFixedTick();

        sink.LastHealth[id].Should().BeApproximately(world.Simulation.Entities.GetHealth(ally).Current, 0.01f).And.BeGreaterThan(max / 2f);
    }

    private static Entity Summon(AuthoritativeWorld world, string creature)
    {
        ReadOnlySpan<int> before = world.Simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
        int count = before.Length;
        _ = world.SubmitAdminActionAsync(new WorldAdminRequest(WorldAdminActionKind.SummonCreature, Conn, StringArg0: creature)).AsTask();
        world.StepFixedTick();
        return world.Simulation.Entities.GetEntity(world.Simulation.Entities.GetPool<AiBrainComponent>().EntitySlots[count]);
    }
}
