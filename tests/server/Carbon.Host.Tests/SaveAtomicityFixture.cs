// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.Auction;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Mail;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy.Bounties;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Entropy;
using Carbon.Application.Mail;
using Carbon.Application.Chat;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.Auction;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Application.World.PlayerTrade;
using Carbon.Economy;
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
using Carbon.Host.Tests.Fakes;
using Carbon.Testing;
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

    private readonly bool _bounties;
    private SharedBounties? _shared;
    private int _nextId;

    private SaveAtomicityFixture(TestDatabase database, PersistenceStores stores, bool bounties)
    {
        _bounties = bounties;
        _database = database;
        _stores = stores;
        this.Power = new PowerSwitch();
        this.World = this.NewCrashingWorld();
    }

    public GameEconomy Economy { get; } = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    public PowerSwitch Power { get; }

    public RecordingOutboundSink Outbound { get; } = new();

    public AuctionFixture.AuctionSink AuctionSink { get; } = new();

    public WorldDirectory World { get; private set; }

    public AuthoritativeWorld TownWorld => this.WorldNamed(Town);

    public uint Log => this.Economy.Items.ResolveId("wood_log");

    public uint Sword => this.Economy.Items.ResolveId("wood_sword");

    public int ChestX => (int)MathF.Floor(this.TownWorld.DefaultSpawnWorldPosition.X / this.TownWorld.TileSize) + 1;

    public int ChestY => (int)MathF.Floor(this.TownWorld.DefaultSpawnWorldPosition.Y / this.TownWorld.TileSize);

    /// <summary>With <paramref name="bounties"/> every world has the bounty board of the database.</summary>
    public static async Task<SaveAtomicityFixture> CreateAsync(bool bounties = false)
    {
        TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        SaveAtomicityFixture fixture = new(database, await database.OpenWithSchemaAsync().ConfigureAwait(true), bounties);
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
        this.Power.FailsOnce = false;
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
            horns += ChunkDelta.Deserialize(record.Payload, 0UL, StructureCatalog.LoadEmbedded()).Battle.DefenceMarks.Values.Count(m => m.IsActive || m.IsHornOwed);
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
            .Any(r => ChunkDelta.Deserialize(r.Payload, 0UL, StructureCatalog.LoadEmbedded()).Props.PropStates.TryGetValue(key, out PropDestructibility state) && state.IsDestroyed);
    }

    public AuctionService NewAuction() =>
        new(
            new CrashingAuction(_stores.Auction, this.Power),
            this.World.AuctionSteps,
            this.AuctionSink,
            () => this.Economy.Config.Auction,
            NullLogger.Instance,
            new ManualClock());

    public async Task<CharacterRecord> CreateCharacterAsync(string name, params (int Slot, uint Item, int Quantity)[] items)
    {
        int n = Interlocked.Increment(ref _nextId);
        Guid accountId = new(n, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1);
        Guid characterId = new(n, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2);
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
            characterId, accountId, name, 100UL, default, at.X, at.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), ManualClock.DefaultStart, Gold: 1000L, WorldId: Town);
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
        delta.Buildings.SetStructureRecord(
            Chunk2D.ToLocalCoord(this.ChestX),
            Chunk2D.ToLocalCoord(this.ChestY),
            new StructureRecord(owner, 0, 0, StructureRotation.North, StructureKind.WoodFloor));
        town.Chunks.ImportDelta(delta);
    }

    public async Task MoveChestAsync(ulong connection, bool take, ushort bagSlot, ushort quantity)
    {
        Task<WorldMutationOutcome> move = this.World.StorageOf(connection)
            .SubmitChestTransferAsync(connection, this.ChestX, this.ChestY, 0, take, bagSlot, quantity, (ushort)this.Log)
            .AsTask();
        await this.PumpAsync(move).ConfigureAwait(true);
        (await move.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    public async Task TradeAsync(ulong from, ulong to, ushort bagSlot, int quantity)
    {
        await this.TradeStepAsync(this.World.PlayerTradeOf(from).SubmitTradeRequestAsync(from, _players[to].NetworkId)).ConfigureAwait(true);
        await this.TradeStepAsync(this.World.PlayerTradeOf(to).SubmitTradeRespondAsync(to, _players[from].NetworkId, accept: true)).ConfigureAwait(true);
        uint id = this.LastTrade(to).SessionId;
        await this.TradeStepAsync(this.World.PlayerTradeOf(from).SubmitTradeOfferAsync(from, id, 0L, [bagSlot], [(ushort)this.Log], [(ushort)quantity])).ConfigureAwait(true);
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
        await Eventually.UntilAsync(() => task.IsCompleted, "the command must be answered", () => this.Step(1), pauseMilliseconds: 2).ConfigureAwait(true);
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
        WorldDirectory reloaded = this.NewWorld(fresh, fresh.Characters, fresh.ChunkDeltas, fresh.WorldRows);
        await reloaded.InitializeAllFromStoreAsync().ConfigureAwait(true);
        reloaded.TryGetWorld(Town, out AuthoritativeWorld? town).Should().BeTrue();
        return this.ChestDelta(town!).Contents.TryGetChest(Chunk2D.ToLocalCoord(this.ChestX), Chunk2D.ToLocalCoord(this.ChestY), out ChestState? chest)
            ? chest!.GetSlot(0).Quantity
            : 0;
    }

    /// <summary>The contract the saved board of a character holds, or null.</summary>
    public async Task<BountyHeldContract?> SavedContractAsync(Guid characterId)
    {
        using PersistenceStores fresh = _database.Open();
        return (await fresh.Bounties.LoadBoardAsync(characterId).ConfigureAwait(true))?.Held;
    }

    /// <summary>The gold the contract in a slot of a hero's board would pay, before any cap.</summary>
    public int RewardGold(PlayerState hero, WorldBountyOutcome board, int slot) =>
        _shared!.Service.GetCharacterContracts(hero.SourceCharacter.Id, board.DayNumber, board.DailyTurnsUsed)[slot].RewardGold;

    public Task<long> ScalarAsync(string sql) => _database.ScalarAsync(sql);

    public void Dispose()
    {
        _stores.Dispose();
        _database.Dispose();
    }

    private ChunkDelta ChestDelta(AuthoritativeWorld town)
    {
        _ = town.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(this.ChestX), Chunk2D.ToChunkCoord(this.ChestY));
        town.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(this.ChestX), Chunk2D.ToChunkCoord(this.ChestY), out ChunkDelta? delta).Should().BeTrue();
        return delta!;
    }

    private WorldDirectory NewCrashingWorld() =>
        this.NewWorld(
            _stores,
            new CrashingCharacters(_stores.Characters, this.Power),
            new CrashingChunks(_stores.ChunkDeltas, this.Power),
            new CrashingRows(_stores.WorldRows, this.Power));

    /// <summary>A letter from a player, sent from the mailbox placed beside them.</summary>
    public async Task<MailResultCode> SendLetterAsync(ulong connection, string to)
    {
        MailFixture.MailSink sink = new();
        MailFixture.LogLines log = new();
        ManualClock time = new();
        ChatParts chat = new(new ChatRules(), new SocialDesk.Recorder(), _stores.ChatModeration, time);
        MailService mail = new(
            new CrashingMail(_stores.Mail, this.Power), this.World.MailSteps, new MailPost(sink, _ => 0UL),
            new MailChatRules(chat.Moderation, []), () => this.Economy.Config.Mail, log, time);
        this.TownWorld.Chunks.Buildings.ForcePlaceStructure(this.ChestX - 1, this.ChestY - 1, StructureKind.Mailbox);
        await this.PumpAsync(mail.SendAsync(connection, to, "hello", 0L, []).AsTask()).ConfigureAwait(true);
        return sink.Last(connection).Result;
    }

    private WorldDirectory NewWorld(PersistenceStores stores, ICharacterStore characters, IChunkDeltaStore chunks, IWorldRowsStore rows)
    {
        GameplayEntropy entropy = TestGameplayEntropy.Create(1UL);
        _shared = _bounties
            ? new SharedBounties(
                new CrashingBounties(_stores.Bounties, this.Power), entropy, TestWorld.Dependencies(this.Outbound).Creatures,
                this.Economy.Items)
            : null;
        SharedWorldState? shared = _shared is null ? null : new SharedWorldState(new InMemoryTowerStore(), _shared);
        return new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template =>
        {
            AuthoritativeWorldDependencies dependencies = TestWorld.Dependencies(template, this.Outbound) with
            {
                ChunkDeltaStore = chunks,
                CharacterStore = characters,
                FarmPlots = stores.FarmPlots,
                WorldRows = rows,
                Economy = this.Economy,
            };
            return shared is null ? dependencies : dependencies with { Entropy = entropy, Shared = shared };
        });
    }

    private PlayerTradeStatusSnapshot LastTrade(ulong connection) =>
        this.Outbound.PlayerTradeStatuses.Last(s => s.ConnectionId == connection).Status;

    private Task TradeCommandAsync(ulong connection, uint id, PlayerTradeAction action)
    {
        this.TownWorld.TradeTable.TryGet(connection, out ActivePlayerTrade? session).Should().BeTrue();
        return this.TradeStepAsync(this.World.PlayerTradeOf(connection).SubmitTradeCommandAsync(connection, id, action, session!.Agreement.Revision));
    }

    private async Task TradeStepAsync(ValueTask<WorldMutationOutcome> pending)
    {
        Task<WorldMutationOutcome> task = pending.AsTask();
        await this.PumpAsync(task).ConfigureAwait(true);
    }

    private sealed class CrashingBounties(IBountyStore inner, PowerSwitch power) : IBountyStore
    {
        public Task<BountyBoardState?> LoadBoardAsync(Guid characterId, CancellationToken ct = default) => inner.LoadBoardAsync(characterId, ct);

        public async Task SaveBoardsAsync(IReadOnlyList<BountyBoardRecord> boards, CancellationToken ct = default)
        {
            await power.PassBoardGateAsync().ConfigureAwait(false);
            power.Write();
            await inner.SaveBoardsAsync(boards, ct).ConfigureAwait(false);
        }

        public Task ForgetBoardsWithoutContractAsync(CancellationToken ct = default) => inner.ForgetBoardsWithoutContractAsync(ct);
    }

    private sealed class CrashingMail(IMailStore inner, PowerSwitch power) : IMailStore
    {
        public Task ExpireAsync(long nowUnixMs, long keepMs, CancellationToken ct = default) => inner.ExpireAsync(nowUnixMs, keepMs, ct);

        public Task SweepAsync(long finishedBeforeUnixMs, CancellationToken ct = default) => inner.SweepAsync(finishedBeforeUnixMs, ct);

        public Task<MailRecipient?> FindRecipientAsync(string name, CancellationToken ct = default) => inner.FindRecipientAsync(name, ct);

        public Task<MailInbox> ListAsync(Guid characterId, int page, int pageSize, long nowUnixMs, CancellationToken ct = default) =>
            inner.ListAsync(characterId, page, pageSize, nowUnixMs, ct);

        public Task<int> CountUnreadAsync(Guid characterId, long nowUnixMs, CancellationToken ct = default) =>
            inner.CountUnreadAsync(characterId, nowUnixMs, ct);

        public Task<MailRecord?> FindAsync(Guid characterId, long mailId, long nowUnixMs, CancellationToken ct = default) =>
            inner.FindAsync(characterId, mailId, nowUnixMs, ct);

        public Task<bool> MarkReadAsync(Guid characterId, long mailId, CancellationToken ct = default) =>
            inner.MarkReadAsync(characterId, mailId, ct);

        public Task<MailResultCode> DeleteAsync(Guid characterId, long mailId, CancellationToken ct = default) =>
            inner.DeleteAsync(characterId, mailId, ct);

        public Task DeliverAsync(MailRecord mail, long nowUnixMs, CancellationToken ct = default) => inner.DeliverAsync(mail, nowUnixMs, ct);

        public async Task<MailResultCode> SendAsync(MailSendCommit send, CancellationToken ct = default)
        {
            power.Write();
            return await inner.SendAsync(send, ct).ConfigureAwait(false);
        }

        public Task<MailResultCode> ClaimAsync(MailClaimCommit claim, CancellationToken ct = default) => inner.ClaimAsync(claim, ct);

        public Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default) => inner.IsCommittedAsync(operationId, ct);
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

        /// <summary>Set to make the next write of boards alone wait: <see cref="BoardsWaiting"/> completes once it does.</summary>
        public TaskCompletionSource? BoardGate { get; set; }

        public TaskCompletionSource BoardsWaiting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task PassBoardGateAsync()
        {
            if (this.BoardGate is { } gate)
            {
                this.BoardGate = null;
                this.BoardsWaiting.SetResult();
                await gate.Task.ConfigureAwait(false);
            }
        }

        /// <summary>Set to make the store fail once and work again, instead of staying gone.</summary>
        public bool FailsOnce { get; set; }

        public void Write()
        {
            if (this.WritesLeft <= 0)
            {
                if (this.FailsOnce)
                {
                    this.WritesLeft = int.MaxValue;
                }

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

    private sealed class CrashingRows(IWorldRowsStore inner, PowerSwitch power) : IWorldRowsStore
    {
        public async Task CommitAsync(WorldRowsCommit commit, CancellationToken ct = default)
        {
            await power.PassGateAsync().ConfigureAwait(false);
            power.Write();
            await inner.CommitAsync(commit, ct).ConfigureAwait(false);
        }
    }

    private sealed class CrashingAuction(IAuctionStore inner, PowerSwitch power) : IAuctionStore
    {
        public Task ExpireAsync(long nowUnixMs, CancellationToken ct = default) => inner.ExpireAsync(nowUnixMs, ct);

        public Task SweepAsync(long finishedBeforeUnixMs, CancellationToken ct = default) => inner.SweepAsync(finishedBeforeUnixMs, ct);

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
