// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Caverns;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What is built beside a shaft and an ascent, and what the three worlds under one tile keep (ADR-227).</summary>
public sealed class UnderworldGroundRulesTests
{
    private const ulong Connection = 9459UL;

    [Theory]
    [InlineData("cavern", StructureKind.WoodWall)]
    [InlineData("cavern", StructureKind.SpikeTrap)]
    [InlineData("underworld", StructureKind.WoodWall)]
    [InlineData("underworld", StructureKind.SpikeTrap)]
    public void Building_BesideAShaftOrAnAscent_IsRefused(string generator, StructureKind piece)
    {
        AuthoritativeWorld world = TestWorld.Create(new RecordingSink(), d => d with
        {
            WorldKind = WorldKind.Dungeon,
            GeneratorKind = generator,
            ClosedArrivalGround = () => true,
        });
        Enter(world, Connection);
        CaveEntranceSite site = default;
        for (int cell = 1; cell < 20 && !site.Exists; cell++)
        {
            site = world.CaveResolver!.GetCell(cell, 1);
        }

        world.TryGetDeepLanding(in site, out Vector2 landing).Should().BeTrue();
        (int x, int y) = ((int)MathF.Floor(landing.X / 32f), (int)MathF.Floor(landing.Y / 32f));

        Build(world, landing, x + 3, y, piece).Should().Be(OpStatus.Forbidden, "the border tile");
        Build(world, landing, x, y + 3, piece).Should().Be(OpStatus.Forbidden, "the border tile");
        Build(world, landing, x + 4, y, piece).Should().NotBe(OpStatus.Forbidden);
    }

    [Fact]
    public async Task ChangesAtOneTileInThreeWorlds_StayApartThroughARestart()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        (string World, StructureKind Piece)[] changes =
            [("overworld", StructureKind.WoodWall), ("caverns", StructureKind.WoodFence), ("underworld", StructureKind.WoodFloor)];
        WorldDirectory before = await StartAsync(db).ConfigureAwait(true);
        AuthoritativeWorld[] worlds = [.. changes.Select(change => before.Worlds.Single(w => w.WorldId == change.World))];
        (int x, int y) = OpenInAll(worlds);
        for (int i = 0; i < worlds.Length; i++)
        {
            Enter(worlds[i], Connection + (ulong)i);
            worlds[i].Players.TryGetByConnection(Connection + (ulong)i, out PlayerState? state).Should().BeTrue();
            worlds[i].Simulation.Entities.GetTransform(state!.Entity).Position = new Vector2((x - 0.5f) * 32f, (y + 0.5f) * 32f);
            worlds[i].TryPlaceStructure(Connection + (ulong)i, x, y, changes[i].Piece).Status.Should().Be(OpStatus.Ok, changes[i].World);
            for (int tick = 0; tick < 300 && !worlds[i].Chunks.Buildings.TryGetStructure(x, y, out _); tick++)
            {
                worlds[i].StepFixedTick();
            }

            worlds[i].Chunks.Buildings.TryGetStructure(x, y, out _).Should().BeTrue($"the piece stands in {changes[i].World}");
        }

        await before.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        WorldDirectory after = await StartAsync(db).ConfigureAwait(true);

        foreach ((string worldId, StructureKind piece) in changes)
        {
            AuthoritativeWorld world = after.Worlds.Single(w => w.WorldId == worldId);
            world.Chunks.UpdateAroundPosition(new Vector2(x * 32f, y * 32f), chunkRadius: 2, evictionRadius: 8);
            world.Chunks.Buildings.TryGetStructure(x, y, out Carbon.Maps.Building.Structures.StructureTile kept)
                .Should().BeTrue($"{worldId} kept its piece");
            kept.Type.Should().Be(piece, worldId);
        }
    }

    // A tile with open ground around it in every one of the worlds.
    private static (int X, int Y) OpenInAll(AuthoritativeWorld[] worlds)
    {
        for (int y = 40; y < 400; y++)
        {
            for (int x = 40; x < 400; x += 3)
            {
                if (worlds.All(world => IsOpen(world, x, y)))
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("No tile is open in every world.");
    }

    private static bool IsOpen(AuthoritativeWorld world, int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -2; dx <= 1; dx++)
            {
                _ = world.Chunks.Chunks.LoadTile(x + dx, y + dy);
                if (!world.Chunks.NavGrid.IsWalkable(x + dx, y + dy))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void Enter(AuthoritativeWorld world, ulong connectionId)
    {
        CharacterRecord builder = new(
            Guid.NewGuid(), Guid.NewGuid(), "Builder" + connectionId.ToString(System.Globalization.CultureInfo.InvariantCulture), 1,
            new CharacterLook(1, 0, []), world.DefaultSpawnWorldPosition.X, world.DefaultSpawnWorldPosition.Y, 100f, 100f, 0, [],
            ManualClock.DefaultStart);
        world.TryEnterWorld(connectionId, builder).Status.Should().Be(OpStatus.Ok);
    }

    private static async Task<WorldDirectory> StartAsync(CarbonDatabase db)
    {
        WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template =>
            TestWorld.Dependencies(template, new TestSinks()) with { ChunkDeltaStore = db.ChunkDeltas, WorldRows = db.WorldRows });
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
        return directory;
    }

    // The builder stands on open ground within reach; the ground is loaded so only the rules decide.
    private static OpStatus Build(AuthoritativeWorld world, Vector2 stand, int tileX, int tileY, StructureKind piece)
    {
        world.Chunks.UpdateAroundPosition(new Vector2(tileX * 32f, tileY * 32f), chunkRadius: 2, evictionRadius: 8);
        world.Players.TryGetByConnection(Connection, out PlayerState? state).Should().BeTrue();
        world.Simulation.Entities.GetTransform(state!.Entity).Position = stand;
        return world.TryPlaceStructure(Connection, tileX, tileY, piece).Status;
    }
}
