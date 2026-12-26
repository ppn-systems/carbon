// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Host.Tests;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;
using Carbon.Testing;

namespace Carbon.Desktop.Tests;

/// <summary>A standing player that the server moves sees it with the next state, although no tick is left to compare.</summary>
public sealed class StandingDisplacementTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const ulong Conn = 1UL;
    private const ulong Seed = 42UL;
    private const float Tile = 32f;
    private const int FieldX = 1200;
    private const int FieldY = -6000;

    [Theory]
    [InlineData(0, 3)]
    [InlineData(30, 1)]
    [InlineData(30, 3)]
    [InlineData(30, 5)]
    public async Task AWalkAStopAndAShove_OnlyTheShoveCorrectsTheClient(int walked, int latency)
    {
        AuthoritativeWorld server = TestWorld.Create(new TestSinks(), d => d with
        {
            WorldSeed = Seed,
            TileSize = Tile,
            Frequency = ProceduralWorldGenerator.DefaultFrequency,
        });
        MultiplayerSession client = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable scope = client.ConfigureAwait(false);
        ChunkWorld2D map = new(new ProceduralWorldGenerator(Seed), Tile);
        Lay(server.Chunks);
        Lay(map);

        Vector2 start = new(FieldX * Tile, (FieldY + 0.5f) * Tile);
        _ = server.TryEnterWorld(Conn, new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Stander", 100UL, default, start.X, start.Y, 100f, 100f, 0,
            [], DateTimeOffset.UnixEpoch));
        server.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();

        WorldSimulation sim = new(tickRate: 30) { WorldPhysics = map.Physics };
        Entity player = sim.SpawnEntity(start, radius: 7f);
        sim.Entities.SetVelocity(player, new Velocity2D(0f, 0f, 5f));
        ReplicatedWorld world = (ReplicatedWorld)Field("_world").GetValue(client)!;
        world.Simulation = sim;
        world.ChunkWorld = map;
        world.Kind = WorldKind.Overworld;
        world.GeneratorKind = "procedural";
        LocalAvatar avatar = (LocalAvatar)Field("_avatar").GetValue(client)!;
        avatar.Entity = player;
        PendingCorrection correction = (PendingCorrection)Field("_correction").GetValue(client)!;

        double dt = sim.Clock.DeltaTime;
        uint tick = 0U;
        List<Vector2> states = [];
        int corrections = 0;

        Vector2 ServerAt() => server.Simulation.Entities.GetTransform(state!.Entity).Position;
        Vector2 ClientAt() => sim.Entities.GetTransform(player).Position;

        // One tick: the input reaches the server `latency` ticks late, and its state reaches the client as late again.
        // A standing client sends only the tick on which it stopped, so the acknowledged tick stays there.
        void Step()
        {
            tick++;
            Clear(server.Simulation, state!.Entity);
            int input = (int)tick - latency;
            if (input >= 1 && input <= walked + 1)
            {
                server.EnqueueMoveInput(Conn, (uint)input, input <= walked ? Vector2.UnitX : Vector2.Zero, sprint: false, jump: false);
            }

            server.StepFixedTick();
            states.Add(ServerAt());

            int seen = (int)tick - latency;
            if (seen >= 1)
            {
                int ack = walked == 0 ? 0 : Math.Clamp(seen - latency, 0, walked + 1);
                correction.Set((ulong)ack, (uint)ack, states[seen - 1]);
            }

            float before = avatar.VisualOffset.Length();
            client.Update(dt, tick <= walked ? Vector2.UnitX : Vector2.Zero, sprint: false);
            if (avatar.VisualOffset.Length() > before + 0.5f)
            {
                corrections++;
            }
        }

        for (int i = 0; i < walked + 90; i++)
        {
            Step();
        }

        corrections.Should().Be(0, "walking and stopping are predicted");
        Vector2.Distance(ClientAt(), ServerAt()).Should().BeLessThan(0.5f);

        Vector2 shoved = ServerAt() + new Vector2(0f, 40f);
        server.Simulation.Entities.GetTransform(state!.Entity).Position = shoved;
        for (int i = 0; i <= latency; i++)
        {
            Step();
        }

        Vector2.Distance(ClientAt(), shoved).Should().BeLessThan(0.5f, "the first state after the shove shows it");
        avatar.VisualOffset.Length().Should().BeInRange(20f, 41f, "the shove is smoothed, not snapped");

        for (int i = 0; i < 30; i++)
        {
            Step();
        }

        corrections.Should().Be(1);
        Vector2.Distance(ClientAt(), shoved).Should().BeLessThan(0.5f);
    }

    private static FieldInfo Field(string name) => typeof(MultiplayerSession).GetField(name, Private)!;

    private static void Clear(WorldSimulation simulation, Entity walker)
    {
        foreach (int slot in simulation.Entities.GetPool<Velocity2D>().EntitySlots.ToArray())
        {
            Entity other = simulation.Entities.GetEntity(slot);
            if (other != walker)
            {
                simulation.DespawnEntity(other);
            }
        }
    }

    private static void Lay(ChunkWorld2D world)
    {
        for (int y = FieldY - 4; y <= FieldY + 4; y++)
        {
            for (int x = FieldX - 10; x <= FieldX + 40; x++)
            {
                world.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            }
        }
    }
}
