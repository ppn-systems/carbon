// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Host.Tests;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-105: the client session and the server world ride the same way, and others see the mount.</summary>
public sealed class MountRideTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const ulong Conn = 1UL;
    private const ulong Seed = 42UL;
    private const float Tile = 32f;
    private const int FieldX = 1200;
    private const int FieldY = -6000;

    /// <summary>Ticks between a hit on the server and the client hearing of anything.</summary>
    private const int Latency = 6;

    [Fact]
    public async Task ARideWithMountingDismountingAndAHit_IsPredicted_AndTheHitCorrectsItOnce()
    {
        AuthoritativeWorld server = new(
            Seed, Tile, ProceduralWorldGenerator.DefaultFrequency, 30,
            Substitute.For<IChunkDeltaStore>(), Substitute.For<ICharacterStore>(), new NullOutboundSink());
        MultiplayerSession client = new(new DesktopOptions());
        await using ConfiguredAsyncDisposable scope = client.ConfigureAwait(false);
        ChunkWorld2D map = new(new ProceduralWorldGenerator(Seed), Tile);
        Lay(server.Chunks);
        Lay(map);

        Vector2 start = new((FieldX - 30) * Tile, (FieldY + 0.5f) * Tile);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(442U, 1, InstanceId: 1, Durability: 800f));
        bag.SetSlot(1, new ItemSlot(3U, 1, InstanceId: 2, Durability: 100f));
        _ = server.TryEnterWorld(Conn, new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Rider", 100UL, default, start.X, start.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch));
        server.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();

        WorldSimulation sim = new(tickRate: 30) { WorldPhysics = map };
        Entity player = sim.SpawnEntity(start, radius: 7f);
        sim.Entities.SetVelocity(player, new Velocity2D(0f, 0f, 5f));
        ReplicatedWorld world = (ReplicatedWorld)Field("_world").GetValue(client)!;
        world.Simulation = sim;
        world.ChunkWorld = map;
        world.Kind = WorldKind.Overworld;
        world.GeneratorKind = "procedural";
        ((LocalAvatar)Field("_avatar").GetValue(client)!).Entity = player;
        ((StatusEffectState)Field("_statusEffects").GetValue(client)!).Definitions = StatusEffectCatalog.LoadShippedDefaults();
        client.Inventory.SetSlot(0, bag.GetSlot(0));
        client.Inventory.SetSlot(1, bag.GetSlot(1));
        client.SelectHotbarSlot(0);

        double dt = sim.Clock.DeltaTime;
        uint tick = 0U;
        List<(Vector2 Position, Vector2 Velocity)> sent = [];
        float longest = 0f;
        float shortest = float.MaxValue;

        void Step()
        {
            Vector2 from = server.Simulation.Entities.GetTransform(state!.Entity).Position;
            Clear(server.Simulation, state.Entity);
            server.EnqueueMoveInput(Conn, ++tick, Vector2.UnitX, sprint: false, jump: false);
            server.StepFixedTick();
            client.Update(dt, Vector2.UnitX, sprint: false);
            Vector2 to = server.Simulation.Entities.GetTransform(state.Entity).Position;
            sent.Add((to, server.Simulation.Entities.GetVelocity(state.Entity).Linear));
            longest = MathF.Max(longest, to.X - from.X);
            shortest = MathF.Min(shortest, to.X - from.X);
        }

        float Error() => Vector2.Distance(
            sim.Entities.GetTransform(player).Position,
            server.Simulation.Entities.GetTransform(state!.Entity).Position);

        void Ride(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                Step();
                Error().Should().BeLessThan(0.05f, $"tick {tick}");
            }
        }

        void Select(byte slot)
        {
            client.SelectHotbarSlot(slot);
            server.TrySelectHotbarSlot(Conn, slot);
        }

        Ride(20);
        Select(1); // dismount
        Ride(20);
        Select(0); // mount again
        Ride(20);

        // The hit lands on the server; the client hears of the status and the positions some ticks later.
        state!.IsGodMode = false;
        Hit(server, state);
        state.IsGodMode = true;
        uint hitAt = tick;
        for (int i = 0; i < Latency; i++)
        {
            Step();
        }

        Error().Should().BeGreaterThan(5f, "the client still rides at the mount's speed");
        using StatusEffectSync sync = Unsaddled();
        _ = typeof(MultiplayerSession).GetMethod("OnStatusEffectSync", Private)!.Invoke(client, [sync]);

        // Every later tick the client receives the position the server had Latency ticks before.
        int corrections = 0;
        for (uint ack = hitAt + 1U; ack < hitAt + 30U; ack++)
        {
            Field("_pendingServerAckTick").SetValue(client, ack);
            Field("_pendingServerReconcile").SetValue(client, sent[(int)ack - 1].Position);
            Field("_pendingServerVelocity").SetValue(client, sent[(int)ack - 1].Velocity);
            Field("_hasServerReconcile").SetValue(client, true);
            LocalAvatar avatar = (LocalAvatar)Field("_avatar").GetValue(client)!;
            Vector2 before = avatar.VisualOffset;
            Step();
            if (avatar.VisualOffset.Length() > before.Length() + 0.5f)
            {
                corrections++;
            }

            Error().Should().BeLessThan(0.5f, $"tick {tick} after the correction");
        }

        corrections.Should().Be(1);
        longest.Should().BeApproximately(180f / 30f * 2.15f, 0.05f);
        shortest.Should().BeApproximately(180f / 30f, 0.05f);
    }

    [Theory]
    [InlineData(440U, MountRenderer.Breed.Horse)]
    [InlineData(441U, MountRenderer.Breed.Wolf)]
    [InlineData(442U, MountRenderer.Breed.Stag)]
    public void AnotherPlayerHoldingAMount_IsDrawnRiding_UnlessThrownOrInADungeon(uint item, MountRenderer.Breed breed)
    {
        ChunkWorld2D map = new(new ProceduralWorldGenerator(Seed), Tile);
        Lay(map);
        Vector2 at = new(FieldX * Tile, FieldY * Tile);
        AuthoritativeWorld rules = new(
            Seed, Tile, ProceduralWorldGenerator.DefaultFrequency, 30,
            Substitute.For<IChunkDeltaStore>(), Substitute.For<ICharacterStore>(), new NullOutboundSink());
        rules.ItemRules.Items.TryGet(item, out ItemArchetype? held).Should().BeTrue();

        MountRenderer.Resolve(map, WorldKind.Overworld, "overworld", held, ActorVisualEffectMask.None, at).Should().Be(breed);
        MountRenderer.Resolve(map, WorldKind.Overworld, "overworld", held, ActorVisualEffectMask.Unsaddled, at).Should().Be(MountRenderer.Breed.None);
        MountRenderer.Resolve(map, WorldKind.Dungeon, "caverns", held, ActorVisualEffectMask.None, at).Should().Be(MountRenderer.Breed.None);
    }

    private static StatusEffectSync Unsaddled() => new()
    {
        EffectIds = new ushort[] { 21 },
        Stacks = new byte[] { 1 },
        RemainingMs = new uint[] { 6000 },
        DurationMs = new uint[] { 6000 },
        Magnitudes = new float[] { 0f },
        SourceKinds = new byte[] { 4 },
        SourceIds = new ushort[] { 0 },
        Levels = new byte[] { 1 },
    };

    private static FieldInfo Field(string name) => typeof(MultiplayerSession).GetField(name, Private)!;

    private static void Hit(AuthoritativeWorld world, PlayerState state)
    {
        MethodInfo damage = typeof(AuthoritativeWorld).GetMethod("ApplyDamageToPlayerLocked", Private)!;
        Vector2 at = world.Simulation.Entities.GetTransform(state.Entity).Position;
        for (int i = 0; i < 50 && !world.StatusRules.HasActiveKey(state.Entity, MountRules.UnsaddledEffectKey); i++)
        {
            _ = damage.Invoke(world, [state, 0UL, state.Entity, state.Session.PlayerNetworkId, at, 2f, default(Carbon.Progression.Characters.DamageKind), null, 0f, (byte)1]);
        }
    }

    private static void Clear(WorldSimulation simulation, Entity rider)
    {
        foreach (int slot in simulation.Entities.GetPool<Velocity2D>().EntitySlots.ToArray())
        {
            Entity other = simulation.Entities.GetEntity(slot);
            if (other != rider)
            {
                simulation.DespawnEntity(other);
            }
        }
    }

    private static void Lay(ChunkWorld2D world)
    {
        for (int y = FieldY - 4; y <= FieldY + 4; y++)
        {
            for (int x = FieldX - 40; x <= FieldX + 60; x++)
            {
                world.SetTileAtWorld(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            }
        }
    }
}
