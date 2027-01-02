// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-228 D11: a request to strike what stands behind a cracked wall is answered as one at an empty tile.</summary>
public sealed class HiddenChamberRequestTests
{
    private const ulong Digger = 771UL;

    [Fact]
    public async Task AStrikeAtAStoneInAClosedChamber_GivesNothing_AndTellsNothing()
    {
        RecordingSink sink = new();
        AuthoritativeWorld world = TestWorld.Create(sink, d => d with
        {
            WorldId = "caverns",
            WorldKind = WorldKind.Dungeon,
            GeneratorKind = WorldGeneratorKinds.Cavern,
            WorldSeed = 1337UL,
        });
        CavernWorldGenerator caverns = (CavernWorldGenerator)world.Chunks.Generator;
        HiddenChamberSite chamber = FirstChamber(caverns);
        foreach ((int cx, int cy) in chamber.Wall.AddRange(chamber.Floor))
        {
            _ = world.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(cx), Chunk2D.ToChunkCoord(cy));
        }

        (int x, int y) = StoneIn(world.Chunks, chamber);
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), "Digger", 100UL, default, (x + 1.5f) * 32f, (y + 0.5f) * 32f, 100f, 100f, 0, [],
            DateTimeOffset.UnixEpoch, Flags: CharacterTraits.StarterLoadoutGranted);
        world.TryEnterWorld(Digger, hero).Status.Should().Be(OpStatus.Ok);
        world.Players.TryGetByConnection(Digger, out PlayerState? player).Should().BeTrue();
        world.Simulation.Entities.GetTransform(player!.Entity).Position = new Vector2((x + 1.5f) * 32f, (y + 0.5f) * 32f);
        world.Chunks.Props.TryGetPropAt(x, y, out MapProp before).Should().BeTrue();

        WorldMutationOutcome closed = await Strike(world, x, y).ConfigureAwait(true);

        closed.Status.Should().Be(OpStatus.NotFound, "as for an empty tile");
        world.Chunks.Props.TryGetPropAt(x, y, out MapProp after).Should().BeTrue();
        after.Destructibility.CurrentDurability.Should().Be(before.Destructibility.CurrentDurability);
        sink.PlayerActs.Should().BeEmpty();

        (int wx, int wy) = chamber.Wall[0];
        world.Chunks.PropEdits.Strikes.TryDamagePropAt(wx, wy, 100_000f, toolHarvestTier: 3, respawnAtTick: 0UL, out _).Should().BeTrue();
        WorldMutationOutcome opened = await Strike(world, x, y).ConfigureAwait(true);

        opened.Status.Should().NotBe(OpStatus.NotFound, "the stone is there to strike");
    }

    private static async Task<WorldMutationOutcome> Strike(AuthoritativeWorld world, int x, int y)
    {
        Task<WorldMutationOutcome> request = world.SubmitHarvestPropAsync(Digger, x, y).AsTask();
        world.StepFixedTick();
        return await request.ConfigureAwait(true);
    }

    private static HiddenChamberSite FirstChamber(CavernWorldGenerator caverns)
    {
        for (int cy = -4; cy <= 4; cy++)
        {
            for (int cx = -4; cx <= 4; cx++)
            {
                if (caverns.HiddenChamberOf(cx, cy) is { } chamber)
                {
                    return chamber;
                }
            }
        }

        throw new InvalidOperationException("The seed has no hidden chamber near its start.");
    }

    private static (int X, int Y) StoneIn(ChunkWorld2D world, HiddenChamberSite chamber)
    {
        foreach ((int x, int y) in chamber.Floor)
        {
            if (world.Props.TryGetPropAt(x, y, out MapProp prop) && prop.Destructibility.IsDestructible)
            {
                return (x, y);
            }
        }

        throw new InvalidOperationException("The chamber holds no stone.");
    }
}
