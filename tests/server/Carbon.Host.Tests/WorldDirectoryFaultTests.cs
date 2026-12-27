// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Worlds;
using Carbon.Progression.Achievements;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>What the directory does over all worlds holds when one of them fails.</summary>
public sealed class WorldDirectoryFaultTests
{
    private const ulong Conn = 71UL;
    private const ulong Friend = 72UL;
    private const ulong Watcher = 73UL;

    [Fact]
    public async Task Flush_WhenAWorldFailsToSave_SavesTheAchievementsAndReportsTheFailure()
    {
        ICharacterStore characters = Substitute.For<ICharacterStore>();
        characters.SaveBatchAsync(Arg.Any<IReadOnlyList<CharacterRecord>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("characters down")));
        WorldDirectory directory = Create(characters);
        AchievementProbe achievements = new();
        directory.Shared.Achievements.Set(achievements.Ledger);
        directory.Shared.AchievementStorage.Set(achievements.Storage);
        CharacterRecord hero = Record("Hero", "skyhaven");
        directory.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
        achievements.Ledger.Add(hero.Id, AchievementCounter.Crafted);
        directory.LeaveWorld(Conn).Should().BeTrue();

        Func<Task> flush = () => directory.FlushDirtyPersistenceAsync();

        await flush.Should().ThrowAsync<Exception>();
        (await achievements.Store.LoadAsync(hero.Id)).Should().NotBeNull();
    }

    [Fact]
    public async Task Flush_WhenOneWorldOwesACharacter_WritesItBeforeTheWorldThatHoldsThem()
    {
        List<string> saved = [];
        bool down = true;
        ICharacterStore characters = Substitute.For<ICharacterStore>();
        IWorldRowsStore rows = Substitute.For<IWorldRowsStore>();
        // A world with unsaved plots commits its characters with them: both kinds of write go into one list.
        rows.CommitAsync(Arg.Any<WorldRowsCommit>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            if (down)
            {
                return Task.FromException(new InvalidOperationException("plots down"));
            }

            saved.AddRange(call.Arg<WorldRowsCommit>().Characters.Select(record => "owing:" + record.Name));
            return Task.CompletedTask;
        });
        characters.SaveBatchAsync(Arg.Any<IReadOnlyList<CharacterRecord>>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            if (down)
            {
                return Task.FromException(new InvalidOperationException("characters down"));
            }

            saved.AddRange(call.Arg<IReadOnlyList<CharacterRecord>>().Select(record => "holding:" + record.Name));
            return Task.CompletedTask;
        });
        WorldDirectory directory = Create(characters, farming: true, rows);
        directory.Worlds[0].WorldId.Should().Be("skyhaven", "the world that owes must not be first of its own accord");
        CharacterRecord borin = Record("Borin", "overworld");
        directory.TryEnterWorld(Friend, borin).Status.Should().Be(OpStatus.Ok);
        directory.TryGetWorld("overworld", out AuthoritativeWorld? fields).Should().BeTrue();
        (int x, int y) = fields!.SpawnTile;
        fields.Chunks.LayTile(x + 1, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
        // Handed on while a plot of theirs is not stored, they are owed by the world they left.
        fields.PlaceOwnedStructure(borin.Id, x + 1, y, StructureKind.FarmPlot, StructureRotation.North).Should().Be(BuildOutcomeCode.Ok);
        (await directory.Operator.SubmitAdminWorldTransferAsync(Friend, "skyhaven")).Status.Should().Be(OpStatus.Ok);
        directory.Worlds[0].MarkPlayerDirtyForTransfer(Friend);
        down = false;

        await directory.FlushDirtyPersistenceAsync();

        saved.Should().Equal("owing:Borin", "holding:Borin");
    }

    [Fact]
    public async Task Flush_WhenTheFirstWorldFails_StillSavesTheOthers()
    {
        List<string> saved = [];
        ICharacterStore characters = Substitute.For<ICharacterStore>();
        characters.SaveBatchAsync(Arg.Any<IReadOnlyList<CharacterRecord>>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            IReadOnlyList<CharacterRecord> batch = call.Arg<IReadOnlyList<CharacterRecord>>();
            if (batch.Any(record => record.Name == "Alda"))
            {
                return Task.FromException(new InvalidOperationException("characters down"));
            }

            saved.AddRange(batch.Select(record => record.Name));
            return Task.CompletedTask;
        });
        WorldDirectory directory = Create(characters);
        directory.TryEnterWorld(Conn, Record("Alda", "skyhaven")).Status.Should().Be(OpStatus.Ok);
        directory.TryEnterWorld(Friend, Record("Borin", "overworld")).Status.Should().Be(OpStatus.Ok);
        directory.Worlds[0].MarkPlayerDirtyForTransfer(Conn);
        directory.ResolveForConnection(Friend).MarkPlayerDirtyForTransfer(Friend);

        await ((Func<Task>)(() => directory.FlushDirtyPersistenceAsync())).Should().ThrowAsync<Exception>();

        saved.Should().Equal("Borin");
    }

    [Fact]
    public async Task BuildPermission_ForAFriendInAnotherWorld_ChangesOnlyOnATick()
    {
        WorldDirectory directory = Create(Substitute.For<ICharacterStore>());
        directory.TryEnterWorld(Conn, Record("Owner", "skyhaven")).Status.Should().Be(OpStatus.Ok);
        directory.TryEnterWorld(Friend, Record("Friend", "overworld")).Status.Should().Be(OpStatus.Ok);

        Task<WorldMutationOutcome> update = directory.SubmitBuildPermissionUpdateAsync(Conn, "Friend", true).AsTask();
        directory.ResolveForConnection(Conn).StepFixedTick();
        Task early = await Task.WhenAny(update, Task.Delay(TimeSpan.FromMilliseconds(200)));

        early.Should().NotBeSameAs(update, "the right changes on the tick of the directory, not on the thread that asked");
        directory.StepFixedTick();
        (await Eventually.CompletesAsync(update, "the update ends once the fault is lifted")).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task BuildPermission_WithAPlotInAnotherWorld_MovesItsSprinklersOnTheTickOfTheDirectory()
    {
        WorldDirectory directory = Create(Substitute.For<ICharacterStore>(), farming: true);
        CharacterRecord owner = Record("Owner", "skyhaven");
        CharacterRecord friend = Record("Friend", "skyhaven");
        directory.TryEnterWorld(Conn, owner).Status.Should().Be(OpStatus.Ok);
        directory.TryEnterWorld(Friend, friend).Status.Should().Be(OpStatus.Ok);
        directory.TryGetWorld("overworld", out AuthoritativeWorld? fields).Should().BeTrue();
        (int x, int y) = fields!.SpawnTile;
        CharacterRecord watcher = Record("Watcher", "overworld") with
        {
            PositionX = fields.DefaultSpawnWorldPosition.X,
            PositionY = fields.DefaultSpawnWorldPosition.Y,
        };
        directory.TryEnterWorld(Watcher, watcher).Status.Should().Be(OpStatus.Ok);
        fields.Chunks.LayTile(x + 1, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
        fields.Chunks.LayTile(x + 2, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
        fields.PlaceOwnedStructure(friend.Id, x + 1, y, StructureKind.FarmPlot, StructureRotation.North).Should().Be(BuildOutcomeCode.Ok);
        fields.PlaceOwnedStructure(owner.Id, x + 2, y, StructureKind.Sprinkler, StructureRotation.North).Should().Be(BuildOutcomeCode.Ok);
        Sprinkled(fields, x + 1, y).Should().BeFalse("the owner of the sprinkler has given no right yet");

        Task<WorldMutationOutcome> update = directory.SubmitBuildPermissionUpdateAsync(Conn, "Friend", true).AsTask();
        directory.ResolveForConnection(Conn).StepFixedTick();
        (await Eventually.CompletesAsync(update, "the update ends once the fault is lifted")).Status.Should().Be(OpStatus.Ok);

        Sprinkled(fields, x + 1, y).Should().BeFalse("another world changes on the tick of the directory only");
        directory.StepFixedTick();
        Sprinkled(fields, x + 1, y).Should().BeTrue();
    }

    private static bool Sprinkled(AuthoritativeWorld world, int tileX, int tileY)
    {
        using FarmPlotsChangedEvent packet = new();
        world.TryPopulateFarmPlotSync(Watcher, Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), 0, packet).Should().BeTrue();
        for (int i = 0; i < packet.TileXs.Length; i++)
        {
            if (packet.TileXs[i] == tileX && packet.TileYs[i] == tileY)
            {
                return (packet.PlotFlags[i] & FarmPlotsChangedEvent.FlagSprinkled) != 0;
            }
        }

        throw new InvalidOperationException("no plot there");
    }

    private static CharacterRecord Record(string name, string worldId) => new(
        Guid.NewGuid(), Guid.NewGuid(), name, 1, default, 0f, 0f, 100f, 100f, 0,
        InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
        WorldId: worldId);

    private static WorldDirectory Create(ICharacterStore characters, bool farming = false, IWorldRowsStore? rows = null)
    {
        string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        IChunkDeltaStore chunks = Substitute.For<IChunkDeltaStore>();
        return new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new TestSinks()) with
        {
            ChunkDeltaStore = chunks,
            CharacterStore = characters,
            Economy = farming ? GameEconomy.LoadFromDirectory(config) : null,
            Farming = farming ? FarmingRules.LoadFromJson(File.ReadAllText(Path.Combine(config, "farming.json"))) : null,
            FarmingOdds = farming ? FarmingRules.LoadOdds(File.ReadAllText(Path.Combine(config, "farming_odds.json"))) : null,
            FarmPlots = farming ? new MemoryFarmPlotStore() : null,
            WorldRows = farming ? rows ?? new MemoryFarmPlotStore() : new InMemoryWorldRowsStore(characters, chunks),
        });
    }
}
