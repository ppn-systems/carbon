// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-124 where the world is its own kind: cavern traps, and quitting in the tower or a rift.</summary>
public sealed class FairFightArenaTests
{
    [Fact]
    public void CavernTrap_DoesNotSpringOnAProtectedPlayer()
    {
        AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
        {
            WorldSeed = 1337UL,
            TileSize = 32f,
            Frequency = 0.0008f,
            TickRate = 30,
            WorldKind = WorldKind.Dungeon,
            GeneratorKind = "cavern",
            ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
            CharacterStore = Substitute.For<ICharacterStore>(),
            OutboundSink = new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            Entropy = TestGameplayEntropy.Create(1UL),
            Time = new ManualClock(),
        });
        world.TryEnterWorld(1UL, new CharacterRecord(Guid.NewGuid(), Guid.NewGuid(), "Delver", 1, default, 0f, 0f, 100_000f, 100_000f, 0, [], DateTimeOffset.UnixEpoch))
            .Status.Should().Be(OpStatus.Ok);
        world.Players.TryGetByConnection(1UL, out PlayerState? hero).Should().BeTrue();
        Vector2 trap = FindTrap(world, hero!);

        hero!.ProtectedUntilTick = ulong.MaxValue;
        Stand(world, hero, trap);
        hero.NextTrapTriggerTick.Should().Be(0L, "the trap does not spring");

        hero.ProtectedUntilTick = 0UL;
        Stand(world, hero, trap);
        hero.NextTrapTriggerTick.Should().BePositive("the trap is real");
    }

    [Fact]
    public async Task QuitInCombat_InTheTower_LeavesAtOnce()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.EnterAsync(hero).ConfigureAwait(true);
        f.State(hero).LastCombatDamageTick = f.Tower.CurrentTick;

        f.Directory.LeaveWorld(hero.Connection).Should().BeTrue();

        f.Tower.Players.FindByCharacter(hero.Record.Id).Should().BeNull();
    }

    [Fact]
    public async Task QuitInCombat_InARift_LeavesAtOnce()
    {
        using RiftWorldFixture f = new();
        RiftWorldFixture.Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party).ConfigureAwait(true);
        f.State(party[0]).LastCombatDamageTick = f.Rift.CurrentTick;

        _ = await f.DisconnectAsync(party[0]).ConfigureAwait(true);

        f.Rift.Players.FindByCharacter(party[0].Record.Id).Should().BeNull();
    }

    private static void Stand(AuthoritativeWorld world, PlayerState hero, Vector2 at)
    {
        for (int i = 0; i < 3; i++)
        {
            world.Simulation.Entities.SetTransform(hero.Entity, new Transform2D(at));
            world.StepFixedTick();
        }
    }

    // Generates ground around the middle of the map until a spike trap turns up.
    private static Vector2 FindTrap(AuthoritativeWorld world, PlayerState hero)
    {
        hero.ProtectedUntilTick = ulong.MaxValue;
        for (int cy = -12; cy <= 12; cy++)
        {
            for (int cx = -12; cx <= 12; cx++)
            {
                Chunk2D chunk = world.Chunks.GetOrCreateChunk(cx, cy);
                for (int i = 0; i < chunk.Props.Count; i++)
                {
                    MapProp prop = chunk.Props[i];
                    if (prop.Type == MapPropKind.FloorSpikeTrap)
                    {
                        return prop.WorldPosition;
                    }
                }
            }
        }

        throw new InvalidOperationException("no spike trap found in the caverns");
    }
}
