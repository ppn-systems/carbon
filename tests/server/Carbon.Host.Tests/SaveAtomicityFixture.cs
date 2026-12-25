// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.Auction;
using Carbon.Contracts.Items;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.Auction;
using Carbon.Application.World;
using Carbon.Application.World.PlayerTrade;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Items.Catalog;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Abstractions.World.Commerce;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// The shipped worlds on a SQLite database whose stores die after a set number of writes. A second server on the same
/// database then shows what a crash at that point would have left.
/// </summary>
internal sealed class SaveAtomicityFixture : IDisposable
{
    public const string Town = "skyhaven";

    private readonly TestDatabase _database;
    private readonly PersistenceStores _stores;
    private readonly Dictionary<ulong, (Guid Id, ulong NetworkId)> _players = [];

    private SaveAtomicityFixture(TestDatabase database, PersistenceStores stores)
    {
        _database = database;
        _stores = stores;
        this.Power = new PowerSwitch();
        this.World = this.NewCrashingWorld();
    }

    public GameEconomy Economy { get; } = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    public PowerSwitch Power { get; }

    public AuthoritativeWorldMultiplayerTests.RecordingOutboundSink Outbound { get; } = new();

    public AuctionFixture.AuctionSink AuctionSink { get; } = new();

    public WorldDirectory World { get; private set; }

    public AuthoritativeWorld TownWorld => this.WorldNamed(Town);

    public uint Log => this.Economy.Items.ResolveId("wood_log");

    public uint Sword => this.Economy.Items.ResolveId("wood_sword");

    public int ChestX => (int)MathF.Floor(this.TownWorld.DefaultSpawnWorldPosition.X / this.TownWorld.TileSize) + 1;

    public int ChestY => (int)MathF.Floor(this.TownWorld.DefaultSpawnWorldPosition.Y / this.TownWorld.TileSize);

    public static async Task<SaveAtomicityFixture> CreateAsync()
    {
        TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        SaveAtomicityFixture fixture = new(database, await database.OpenWithSchemaAsync().ConfigureAwait(true));
        await fixture.World.InitializeAllFromStoreAsync().ConfigureAwait(true);
        return fixture;
    }

    public AuthoritativeWorld WorldNamed(string id)
    {
        this.World.TryGetWorld(id, out AuthoritativeWorld? world).Should().BeTrue();
        return world!;
    }

    /// <summary>A second server on the same database, with the power back: nobody is in it yet.</summary>
    public async Task RestartAsync()
    {
        this.Power.WritesLeft = int.MaxValue;
        _players.Clear();
        this.World = this.NewCrashingWorld();
        await this.World.InitializeAllFromStoreAsync().ConfigureAwait(true);
    }

    /// <summary>The saved row of a character.</summary>
    public async Task<CharacterRecord> SavedRecordAsync(Guid characterId)
    {
        using PersistenceStores fresh = _database.Open();
        return (await fresh.Characters.FindByIdAsync(characterId).ConfigureAwait(true))!;
    }

    /// <summary>How many guard posts the saved chunks say a war horn went into and has not come back from.</summary>
    public async Task<int> SavedHornsInMarksAsync()
    {
        using PersistenceStores fresh = _database.Open();
        int horns = 0;
        foreach (ChunkDeltaRecord record in await fresh.ChunkDeltas.LoadAllAsync().ConfigureAwait(true))
        {
            horns += ChunkDelta.Deserialize(record.Payload, 0UL, StructureCatalog.LoadEmbedded()).DefenceMarks.Values.Count(m => m.IsActive || m.IsHornOwed);
        }

        return horns;
    }

    /// <summary>Whether the saved chunks hold the prop on the tile as destroyed.</summary>
    public async Task<bool> SavedPropGoneAsync(int tileX, int tileY)
    {
        using PersistenceStores fresh = _database.Open();
        int key = ChunkDelta.ToLocalIndex(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY));
        return (await fresh.ChunkDeltas.LoadAllAsync().ConfigureAwait(true))
            .Where(r => r.WorldId == "overworld" && r.ChunkX == Chunk2D.ToChunkCoord(tileX) && r.ChunkY == Chunk2D.ToChunkCoord(tileY))
            .Any(r => ChunkDelta.Deserialize(r.Payload, 0UL, StructureCatalog.LoadEmbedded()).PropStates.TryGetValue(key, out PropDestructibility state) && state.IsDestroyed);
    }

    public AuctionService NewAuction() =>
        new(
            new CrashingAuction(_stores.Auction, this.Power),
            this.World,
            this.AuctionSink,
            () => this.Economy.Config.Auction,
            NullLogger.Instance,
            TimeProvider.System);

    public async Task<CharacterRecord> CreateCharacterAsync(string name, params (int Slot, uint Item, int Quantity)[] items)
    {
        Guid accountId = Guid.NewGuid();
        string login = "a" + accountId.ToString("N")[..20];
        (await _stores.Accounts.TryCreateAsync(new AccountRecord(accountId, login, login.ToUpperInvariant(), new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false))
            .ConfigureAwait(true)).Should().BeTrue();
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        foreach ((int slot, uint item, int quantity) in items)
        {
            bag.SetSlot(slot, new ItemSlot(item, quantity));
        }

        Vector2 at = this.TownWorld.DefaultSpawnWorldPosition;
        CharacterRecord record = new(
            Guid.NewGuid(), accountId, name, 100UL, default, at.X, at.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UtcNow, Gold: 1000L, WorldId: Town);
        (await _stores.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
        return record;
    }

    public async Task<CharacterRecord> JoinAsync(ulong connection, string name, params (int Slot, uint Item, int Quantity)[] items)
    {
        CharacterRecord record = await this.CreateCharacterAsync(name, items).ConfigureAwait(true);
        this.Enter(connection, record);
        return record;
    }

    public void Enter(ulong connection, CharacterRecord record)
    {
        EnterWorldOutcome outcome = this.World.TryEnterWorld(connection, record);
        outcome.Status.Should().Be(OpStatus.Ok);
        _players[connection] = (record.Id, outcome.PlayerNetworkId);
        this.Step(4);
    }

    /// <summary>An empty chest one tile east of the town spawn, a village's unless <paramref name="owner"/> says otherwise.</summary>
    public void PlaceChest(ulong owner = StructureOwners.Village)
    {
        AuthoritativeWorld town = this.TownWorld;
        town.Chunks.Buildings.ForcePlaceStructure(this.ChestX, this.ChestY, StructureKind.WoodChest);
        ChunkDelta delta = this.ChestDelta(town);
        delta.SetStructureRecord(
            Chunk2D.ToLocalCoord(this.ChestX),
            Chunk2D.ToLocalCoord(this.ChestY),
            new StructureRecord(owner, 0, 0, StructureRotation.North, StructureKind.WoodFloor));
        town.Chunks.ImportDelta(delta);
    }

    public async Task MoveChestAsync(ulong connection, bool take, ushort bagSlot, ushort quantity)
    {
        Task<WorldMutationOutcome> move = this.World.Storage
            .SubmitChestTransferAsync(connection, this.ChestX, this.ChestY, 0, take, bagSlot, quantity, (ushort)this.Log)
            .AsTask();
        await this.PumpAsync(move).ConfigureAwait(true);
        (await move.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    public async Task TradeAsync(ulong from, ulong to, ushort bagSlot, int quantity)
    {
        await this.TradeStepAsync(this.World.PlayerTrade.SubmitTradeRequestAsync(from, _players[to].NetworkId)).ConfigureAwait(true);
        await this.TradeStepAsync(this.World.PlayerTrade.SubmitTradeRespondAsync(to, _players[from].NetworkId, accept: true)).ConfigureAwait(true);
        uint id = this.LastTrade(to).SessionId;
        await this.TradeStepAsync(this.World.PlayerTrade.SubmitTradeOfferAsync(from, id, 0L, [bagSlot], [(ushort)this.Log], [(ushort)quantity])).ConfigureAwait(true);
        await this.TradeCommandAsync(from, id, PlayerTradeAction.Lock).ConfigureAwait(true);
        await this.TradeCommandAsync(to, id, PlayerTradeAction.Lock).ConfigureAwait(true);
        this.Step(3 * 30);
        await this.TradeCommandAsync(from, id, PlayerTradeAction.Confirm).ConfigureAwait(true);
        await this.TradeCommandAsync(to, id, PlayerTradeAction.Confirm).ConfigureAwait(true);
        this.LastTrade(to).Result.Should().Be(PlayerTradeResult.Completed);
    }

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.World.StepFixedTick();
        }
    }

    public async Task PumpAsync(Task task)
    {
        for (int i = 0; i < 4000 && !task.IsCompleted; i++)
        {
            this.Step(1);
            _ = await Task.WhenAny(task, Task.Delay(2)).ConfigureAwait(true);
        }

        task.IsCompleted.Should().BeTrue();
        await task.ConfigureAwait(true);
    }

    /// <summary>A save that is allowed to fail: the power may be gone.</summary>
    public async Task TryFlushAsync()
    {
        try
        {
            await this.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or AggregateException)
        {
        }
    }

    public Dictionary<int, ItemSlot> Bag(ulong connection)
    {
        List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
        this.World.TryGetInventorySnapshot(connection, slots).Should().BeTrue();
        return slots.Where(s => !s.Slot.IsEmpty).ToDictionary(s => (int)s.SlotIndex, s => s.Slot);
    }

    public int Count(ulong connection, uint item) => this.Bag(connection).Values.Where(s => s.ItemId == item).Sum(s => s.Quantity);

    /// <summary>How many of <paramref name="item"/> the saved row of a character holds.</summary>
    public async Task<int> SavedCountAsync(Guid characterId, uint item)
    {
        using PersistenceStores fresh = _database.Open();
        CharacterRecord record = (await fresh.Characters.FindByIdAsync(characterId).ConfigureAwait(true))!;
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        InventoryBinaryCodec.TryDeserializeInto(record.InventoryBlob, bag).Should().BeTrue();
        return bag.Slots.ToArray().Where(s => s.ItemId == item).Sum(s => s.Quantity);
    }

    /// <summary>How many logs the saved chest holds, read by a server started on the database.</summary>
    public async Task<int> SavedChestLogsAsync()
    {
        using PersistenceStores fresh = _database.Open();
        WorldDirectory reloaded = this.NewWorld(fresh.Characters, fresh.ChunkDeltas, fresh.FarmPlots);
        await reloaded.InitializeAllFromStoreAsync().ConfigureAwait(true);
        reloaded.TryGetWorld(Town, out AuthoritativeWorld? town).Should().BeTrue();
        return this.ChestDelta(town!).TryGetChest(Chunk2D.ToLocalCoord(this.ChestX), Chunk2D.ToLocalCoord(this.ChestY), out ChestState? chest)
            ? chest!.GetSlot(0).Quantity
            : 0;
    }

    public Task<long> ScalarAsync(string sql) => _database.ScalarAsync(sql);

    public void Dispose()
    {
        _stores.Dispose();
        _database.Dispose();
    }

    private ChunkDelta ChestDelta(AuthoritativeWorld town)
    {
        _ = town.Chunks.GetOrCreateChunk(Chunk2D.ToChunkCoord(this.ChestX), Chunk2D.ToChunkCoord(this.ChestY));
        town.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(this.ChestX), Chunk2D.ToChunkCoord(this.ChestY), out ChunkDelta? delta).Should().BeTrue();
        return delta!;
    }

    private WorldDirectory NewCrashingWorld() =>
        this.NewWorld(
            new CrashingCharacters(_stores.Characters, this.Power),
            new CrashingChunks(_stores.ChunkDeltas, this.Power),
            new CrashingFarm(_stores.FarmPlots, this.Power));

    private WorldDirectory NewWorld(ICharacterStore characters, IChunkDeltaStore chunks, IFarmPlotStore farm) =>
        new(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
        {
            RiftStore = new InMemoryRiftStore(),
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.WorldSeed,
            TileSize = template.TileSize,
            Frequency = template.Frequency,
            TickRate = 30,
            ChunkDeltaStore = chunks,
            CharacterStore = characters,
            FarmPlots = farm,
            OutboundSink = this.Outbound,
            Economy = this.Economy,
            Logger = NullLogger.Instance,
        });

    private PlayerTradeStatusSnapshot LastTrade(ulong connection) =>
        this.Outbound.PlayerTradeStatuses.Last(s => s.ConnectionId == connection).Status;

    private Task TradeCommandAsync(ulong connection, uint id, PlayerTradeAction action)
    {
        this.TownWorld.PlayerTrades.TryGetSession(connection, out ActivePlayerTrade? session).Should().BeTrue();
        return this.TradeStepAsync(this.World.PlayerTrade.SubmitTradeCommandAsync(connection, id, action, session!.Revision));
    }

    private async Task TradeStepAsync(ValueTask<WorldMutationOutcome> pending)
    {
        Task<WorldMutationOutcome> task = pending.AsTask();
        await this.PumpAsync(task).ConfigureAwait(true);
    }

    /// <summary>The server's power: it lets <see cref="WritesLeft"/> more writes through.</summary>
    internal sealed class PowerSwitch
    {
        public int WritesLeft { get; set; } = int.MaxValue;

        /// <summary>Set to make the next save of a character or commit wait: <see cref="Waiting"/> completes once it does.</summary>
        public TaskCompletionSource? Gate { get; set; }

        public TaskCompletionSource Waiting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task PassGateAsync()
        {
            if (this.Gate is { } gate)
            {
                this.Gate = null;
                this.Waiting.SetResult();
                await gate.Task.ConfigureAwait(false);
            }
        }

        public void Write()
        {
            if (this.WritesLeft <= 0)
            {
                throw new IOException("The server is gone.");
            }

            this.WritesLeft--;
        }
    }

    private sealed class CrashingCharacters(ICharacterStore inner, PowerSwitch power) : ICharacterStore
    {
        public Task<IReadOnlyList<CharacterRecord>> ListByAccountAsync(Guid accountId, CancellationToken ct = default) => inner.ListByAccountAsync(accountId, ct);

        public Task<CharacterRecord?> FindByIdAsync(Guid characterId, CancellationToken ct = default) => inner.FindByIdAsync(characterId, ct);

        public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default) => inner.ExistsByNameAsync(name, ct);

        public Task<bool> TryCreateAsync(CharacterRecord character, CancellationToken ct = default) => inner.TryCreateAsync(character, ct);

        public async Task SaveBatchAsync(IReadOnlyList<CharacterRecord> characters, CancellationToken ct = default)
        {
            await power.PassGateAsync().ConfigureAwait(false);
            power.Write();
            await inner.SaveBatchAsync(characters, ct).ConfigureAwait(false);
        }
    }

    private sealed class CrashingChunks(IChunkDeltaStore inner, PowerSwitch power) : IChunkDeltaStore
    {
        public Task<IReadOnlyList<ChunkDeltaRecord>> LoadAllAsync(CancellationToken ct = default) => inner.LoadAllAsync(ct);

        public async Task SaveBatchAsync(IReadOnlyList<ChunkDeltaRecord> deltas, CancellationToken ct = default)
        {
            power.Write();
            await inner.SaveBatchAsync(deltas, ct).ConfigureAwait(false);
        }
    }

    private sealed class CrashingFarm(IFarmPlotStore inner, PowerSwitch power) : IFarmPlotStore
    {
        public Task<IReadOnlyList<FarmPlotRecord>> LoadAsync(string worldId, CancellationToken ct = default) => inner.LoadAsync(worldId, ct);

        public async Task CommitAsync(FarmCommit commit, CancellationToken ct = default)
        {
            await power.PassGateAsync().ConfigureAwait(false);
            power.Write();
            await inner.CommitAsync(commit, ct).ConfigureAwait(false);
        }
    }

    private sealed class CrashingAuction(IAuctionStore inner, PowerSwitch power) : IAuctionStore
    {
        public Task ExpireAsync(long nowUnixMs, CancellationToken ct = default) => inner.ExpireAsync(nowUnixMs, ct);

        public Task<AuctionSearchResult> SearchAsync(AuctionFilter filter, long nowUnixMs, CancellationToken ct = default) =>
            inner.SearchAsync(filter, nowUnixMs, ct);

        public Task<AuctionListingRecord?> FindAsync(long listingId, CancellationToken ct = default) => inner.FindAsync(listingId, ct);

        public Task<AuctionClaimRecord?> FindClaimAsync(Guid characterId, long listingId, CancellationToken ct = default) =>
            inner.FindClaimAsync(characterId, listingId, ct);

        public Task<IReadOnlyList<AuctionListingRecord>> ListBySellerAsync(Guid characterId, CancellationToken ct = default) =>
            inner.ListBySellerAsync(characterId, ct);

        public Task<IReadOnlyList<AuctionClaimRecord>> ListClaimsAsync(Guid characterId, int limit, CancellationToken ct = default) =>
            inner.ListClaimsAsync(characterId, limit, ct);

        public Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default) => inner.IsCommittedAsync(operationId, ct);

        public async Task<AuctionResultCode> CommitAsync(AuctionCommit commit, CancellationToken ct = default)
        {
            power.Write();
            return await inner.CommitAsync(commit, ct).ConfigureAwait(false);
        }
    }
}
