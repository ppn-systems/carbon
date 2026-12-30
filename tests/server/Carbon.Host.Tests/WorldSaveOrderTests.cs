// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Treasure;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy.Trading;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Farming;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>
/// Which stores one save of a world writes, in which order, what stays unsaved when one of them fails, and what the next
/// save writes (prompt 343).
/// </summary>
public sealed partial class WorldSaveOrderTests
{
    private const ulong ConnA = 34301UL;
    private const ulong ConnB = 34302UL;
    private const ulong ConnC = 34303UL;

    /// <summary>Everything an overworld can change, then three saves: one with a store down, two with all of them up.</summary>
    private static async Task<string> RecordAsync(string? failing, bool traded = false)
    {
        Scene scene = await Scene.OverworldAsync().ConfigureAwait(true);
        scene.ChangeEverything(traded);
        return await scene.SaveThreeTimesAsync(failing).ConfigureAwait(true);
    }

    private sealed class Scene
    {
        private Scene(RecordingStores stores, SharedWorldState shared, AuthoritativeWorld world)
        {
            this.Stores = stores;
            this.Shared = shared;
            this.World = world;
        }

        public RecordingStores Stores { get; }

        public SharedWorldState Shared { get; }

        public AuthoritativeWorld World { get; }

        public static Task<Scene> OverworldAsync() => CreateAsync("overworld");

        public static Task<Scene> RiftAsync() => CreateAsync("rift");

        /// <summary>Two players stay and, in the overworld, one has left and is owed a save.</summary>
        private static async Task<Scene> CreateAsync(string worldId)
        {
            RecordingStores stores = new();
            SharedBounties bounties = new(
                stores.Database.Bounties, TestGameplayEntropy.Create(343UL), TestWorld.Dependencies(new RecordingOutboundSink()).Creatures, items: null);
            SharedWorldState shared = new(stores.Database.Tower, bounties);
            AuthoritativeWorld world = NewWorld(worldId, stores, shared);
            Scene scene = new(stores, shared, world);
            scene.Enter(ConnA, "Alda");
            scene.Enter(ConnB, "Bren");
            if (worldId == "overworld")
            {
                scene.Enter(ConnC, "Cade");
            }

            await world.WaitForCodexHydrationAsync().ConfigureAwait(true);
            await Eventually.UntilAsync(scene.BoardsLoaded, "the boards of who entered are read").ConfigureAwait(true);
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            stores.Calls.Clear();
            stores.RowsCommittedCount = 0;
            return scene;
        }

        public static AuthoritativeWorld NewWorld(string worldId, RecordingStores stores, SharedWorldState shared)
        {
            WorldTemplate template = WorldTemplateCatalog.LoadEmbedded().All.Single(t => t.WorldId == worldId);
            AuthoritativeWorldDependencies dependencies = TestWorld.Dependencies(template, new RecordingOutboundSink()) with
            {
                Entropy = TestGameplayEntropy.Create(343UL),
                ChunkDeltaStore = stores.Database.ChunkDeltas,
                CharacterStore = stores.Database.Characters,
                TraderStock = stores.Database.TraderStocks,
                TreasureStore = stores.Database.TreasureHunts,
                RiftStore = stores.Database.Rift,
                CodexStore = stores.Database.Codex,
                BuildPermissions = stores.Database.BuildPermissions,
                FarmPlots = stores.Database.FarmPlots,
                WorldRows = stores.Database.WorldRows,
                Shared = shared,
            };
            return new AuthoritativeWorld(dependencies);
        }

        public Guid Enter(ulong connection, string name)
        {
            Guid id = new($"00000000-0000-0000-0000-{connection:D12}");
            this.Stores.Names[id] = name;
            Vector2 at = this.World.DefaultSpawnWorldPosition;
            CharacterRecord record = new(
                id, Guid.NewGuid(), name, 1UL, default, at.X, at.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), ManualClock.DefaultStart,
                WorldId: this.World.WorldId);
            this.World.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);
            return id;
        }

        public PlayerState State(ulong connection)
        {
            this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        /// <summary>One change for every store the save of this world writes.</summary>
        public void ChangeEverything(bool traded)
        {
            WorldFeatures parts = WorldProbe.Parts(this.World);
            PlayerState alda = this.State(ConnA);
            PlayerState bren = this.State(ConnB);
            Guid aldaId = alda.SourceCharacter.Id;
            Guid brenId = bren.SourceCharacter.Id;
            (int x, int y) = this.World.SpawnTile;

            this.Shared.TowerLedger.NoteTowerBest(aldaId, 3);
            TraderBook book = Held<TraderBook>(parts.TraderSales);
            book.Import(new TraderSalesRecord(7UL, 1L, [2]));
            book.MarkDirty(7UL);
            if (parts.RiftSaves is { } rifts)
            {
                _ = Held<RiftLedger>(rifts).RecordClear(aldaId, tier: 1, day: 1, dailyLimit: 3);
            }

            _ = alda.Codex.RecordMonsterKill(134);
            this.World.Chunks.Buildings.ForcePlaceStructure(x + 1, y, StructureKind.WoodChest);
            parts.DirtyChunks.MarkTileDirty(x + 1, y);
            this.World.TryUpdateBuildPermission(ConnA, "Bren", allow: true).Should().Be(OpStatus.Ok);
            this.World.MarkPlayerDirtyForTransfer(ConnA);
            this.World.MarkPlayerDirtyForTransfer(ConnB);

            bool farmed = this.World.WorldId == "overworld";
            if (farmed)
            {
                Held<FarmPlotBook>(parts.Flusher).Add(new FarmPlot(x + 2, y, 1UL, 0L, roofed: false, sprinkled: false));
            }

            lock (WorldProbe.Gate(this.World))
            {
                TreasureHuntLedger hunts = Held<TreasureHuntLedger>(parts.HuntFlush);
                hunts.UpsertLocked(new TreasureHuntRecord(aldaId, 1, this.World.WorldId, x, y, x, y));
                hunts.DeleteLocked(brenId);
                if (traded)
                {
                    this.World.Exchanges.MarkTraded(aldaId);
                }
            }

            BountyBoardMemory boards = Held<BountyBoardMemory>(parts.BountyBook!);
            lock (boards.Gate)
            {
                boards.GetOrCreateLocked(aldaId).RecordPayment(parts.Players);
                boards.GetOrCreateLocked(brenId).Day.KeepUnsaved();
            }

            if (farmed)
            {
                Guid cadeId = this.State(ConnC).SourceCharacter.Id;
                this.World.TrySnapshotAndLeaveForTransfer(ConnC, out CharacterRecord? left, out _, out _).Should().BeTrue();
                lock (WorldProbe.Gate(this.World))
                {
                    parts.Owed.OweUnsaved(left!, exchanged: true);
                    parts.Owed.Owes(cadeId).Should().BeTrue();
                }
            }
        }

        public async Task<string> SaveThreeTimesAsync(string? failing)
        {
            List<string> lines = [];
            for (int save = 1; save <= 3; save++)
            {
                this.Stores.Failing.Clear();
                if (save == 1 && failing is not null)
                {
                    _ = this.Stores.Failing.Add(failing);
                }

                string end = "ok";
                try
                {
                    await this.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
                }
                catch (Exception ex) when (ex is IOException or AggregateException)
                {
                    end = ex.GetType().Name;
                }

                lines.AddRange(this.Stores.Calls);
                lines.Add($"-- save {save}: {end}");
                this.Stores.Calls.Clear();
            }

            return string.Join('\n', lines);
        }

        private bool BoardsLoaded()
        {
            BountyBoardMemory boards = Held<BountyBoardMemory>(WorldProbe.Parts(this.World).BountyBook!);
            lock (boards.Gate)
            {
                return this.Stores.Names.Keys.All(id => boards.TryGetLocked(id, out BountyBoardEntry? entry) && !entry.IsHydrating);
            }
        }

        /// <summary>What <paramref name="owner"/> holds of a type, whatever it calls it.</summary>
        private static T Held<T>(object owner) =>
            (T)owner.GetType()
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Single(f => f.FieldType == typeof(T))
                .GetValue(owner)!;
    }
}
