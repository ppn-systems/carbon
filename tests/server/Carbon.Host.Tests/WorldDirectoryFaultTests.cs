// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Worlds;
using Carbon.Progression.Achievements;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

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
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        db.BeforeWriteHook = (table, _) =>
        {
            if (table == "characters")
            {
                throw new InvalidOperationException("characters down");
            }
        };
        WorldDirectory directory = Create(db);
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
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        db.BeforeWriteHook = (table, _) =>
        {
            if (down && table is "world_rows" or "characters")
            {
                throw new InvalidOperationException("store down");
            }
        };
        db.WorldRows.AfterCommitHook = commit =>
            saved.AddRange(commit.Characters.Select(record => "owing:" + record.Name));
        db.Characters.AfterSaveBatchHook = batch =>
            saved.AddRange(batch.Select(record => "holding:" + record.Name));
        WorldDirectory directory = Create(db, farming: true);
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
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        bool firstCall = true;
        db.BeforeWriteHook = (table, _) =>
        {
            if (table == "characters" && firstCall)
            {
                firstCall = false;
                throw new InvalidOperationException("characters down");
            }
        };
        db.Characters.AfterSaveBatchHook = batch =>
            saved.AddRange(batch.Select(record => record.Name));
        db.WorldRows.AfterCommitHook = commit =>
            saved.AddRange(commit.Characters.Select(record => record.Name));
        WorldDirectory directory = Create(db);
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
        WorldDirectory directory = Create(TestWorld.EphemeralDatabase);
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
        WorldDirectory directory = Create(TestWorld.EphemeralDatabase, farming: true);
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
        return packet.Plots.Any(p => p.TileX == tileX && p.TileY == tileY && p.Marks.HasFlag(FarmPlotMarks.Sprinkled));
    }

    private static CharacterRecord Record(string name, string worldId) => new(
        Guid.NewGuid(), Guid.NewGuid(), name, 1, default, 0f, 0f, 100f, 100f, 0,
        InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
        WorldId: worldId);

    private static WorldDirectory Create(CarbonDatabase db, bool farming = false)
    {
        string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        return new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new TestSinks()) with
        {
            ChunkDeltaStore = db.ChunkDeltas,
            CharacterStore = db.Characters,
            Economy = farming ? GameEconomy.LoadFromDirectory(config) : null,
            Farming = farming ? FarmingRules.LoadFromJson(File.ReadAllText(Path.Combine(config, "farming.json"))) : null,
            FarmingOdds = farming ? FarmingRules.LoadOdds(File.ReadAllText(Path.Combine(config, "farming_odds.json"))) : null,
            FarmPlots = farming ? db.FarmPlots : null,
            WorldRows = db.WorldRows,
        });
    }
}
