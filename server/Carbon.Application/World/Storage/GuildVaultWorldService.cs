// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Social;
using Carbon.Economy.Currency;
using Carbon.Economy.Vault;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Application.World.Replication;

namespace Carbon.Application.World.Storage;

/// <summary>
/// The world half of the guild vault (ADR-085). Prepare (tick) takes from the player only what leaves them (a deposited
/// stack, donated gold), holds their saves and builds the record the vault transaction writes; a withdrawn stack is in
/// that record but not yet in the live bag. Complete (tick) gives it, or returns what did not move. So the live bag never
/// holds more than the truth. Everything but the submits runs under the world lock.
/// </summary>
internal sealed class GuildVaultWorldService : IPreparedStepWorld<GuildVaultTicket>
{
    private static readonly Lazy<(int X, int Y)> s_tile = new(ReadSkyhavenTile);

    private readonly HeldCommitQueue<GuildVaultTicket> _queue;
    private readonly HeldCharacterSettlement _settlement;
    private readonly BagReplicator _replicator;
    private readonly PlayerRegistry _players;
    private readonly LivingPlayers _living;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly CharacterPersistenceService _persistence;
    private readonly WorldTables _tables;
    private readonly Action<PlayerState> _markInventoryDirty;
    private readonly Func<ulong, bool> _isBagLocked;
    private readonly IWorldClock _clock;
    private readonly float _tileSize;
    private readonly bool _hasChest;

    /// <summary>Gets what is told the connection whose opening of the chest succeeded (ADR-135).</summary>
    public Action<ulong>? Opened { get; init; }

    public GuildVaultWorldService(
        string worldId,
        PlayerRegistry players, LivingPlayers living,
        ChunkWorld2D chunkWorld,
        float tileSize,
        CharacterPersistenceService persistence,
        HeldCharacterSettlement settlement,
        BagReplicator replicator,
        WorldTables tables,
        Action<PlayerState> markInventoryDirty,
        Func<ulong, bool> isBagLocked,
        IWorldClock clock)
    {
        _hasChest = HasChest(worldId);
        _players = players;
        _living = living;
        _chunkWorld = chunkWorld;
        _tileSize = tileSize;
        _persistence = persistence;
        _tables = tables;
        _markInventoryDirty = markInventoryDirty;
        _isBagLocked = isBagLocked;
        _clock = clock;
        _settlement = settlement;
        _replicator = replicator;
        _queue = new HeldCommitQueue<GuildVaultTicket>(ticket => ticket.Result = this.PrepareLocked(ticket), this.CompleteLocked);
    }

    /// <summary>Gets the tile of the guild chest in Skyhaven.</summary>
    public static (int X, int Y) ChestTile => s_tile.Value;

    /// <summary>Gets whether the tile holds the guild vault chest in the world <paramref name="worldId"/>.</summary>
    public static bool IsGuildChest(string worldId, int tileX, int tileY) => HasChest(worldId) && (tileX, tileY) == ChestTile;

    private static bool HasChest(string worldId) => string.Equals(worldId, GuildVaultSite.WorldId, StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets whether a vault operation of this player is waiting for its commit. Call under the world lock.</summary>
    public bool IsBusy(ulong connectionId) =>
        _players.TryGetByConnection(connectionId, out PlayerState? state) && _persistence.IsHeld(state.SourceCharacter.Id);

    /// <summary>Gets the tick queue; the world completes, drains and closes it.</summary>
    public HeldCommitQueue<GuildVaultTicket> Commits => _queue;

    /// <inheritdoc/>
    public ValueTask CompleteAsync(GuildVaultTicket ticket, bool committed) => _queue.CompleteAsync(ticket, committed);

    public async ValueTask PrepareAsync(GuildVaultTicket ticket)
    {
        System.ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        ArgumentNullException.ThrowIfNull(ticket);
        WorldCommandKind kind = WorldCommandKind.GuildVaultOpen + (byte)ticket.Action;
        // A save the tick asks for runs here, off the tick, and the request is prepared again (twice at most).
        for (int attempt = 0; ; attempt++)
        {
            ticket.SaveFirst = null;
            if (!await _queue.PrepareAsync(kind, ticket.ConnectionId, ticket).ConfigureAwait(false))
            {
                ticket.Result = GuildVaultResult.Unavailable;
                return;
            }

            if (ticket.SaveFirst is not { } save)
            {
                return;
            }

            if (attempt == 2)
            {
                ticket.Result = GuildVaultResult.Unavailable;
                return;
            }

            await save.ConfigureAwait(false);
        }
    }

    private static (int X, int Y) ReadSkyhavenTile()
    {
        using Stream map = typeof(HandCraftedMapCatalog).Assembly.GetManifestResourceStream("Carbon.Maps.Worlds.skyhaven.json")
            ?? throw new InvalidOperationException("The embedded Skyhaven map is missing.");
        return GuildVaultSite.ReadTile(map);
    }

    private static InventoryContainer Copy(InventoryContainer bag)
    {
        InventoryContainer copy = new(bag.Capacity);
        ReadOnlySpan<ItemSlot> slots = bag.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            copy.SetSlot(i, slots[i]);
        }

        return copy;
    }

    private GuildVaultResult PrepareLocked(GuildVaultTicket ticket)
    {
        if (!_living.TryGet(ticket.ConnectionId, out PlayerState? state, out Vector2 position) || state.SourceCharacter.Id != ticket.CharacterId)
        {
            return GuildVaultResult.Unavailable;
        }

        (int x, int y) = ChestTile;
        if (!_hasChest ||
            !StationReach.CanReachTile(_chunkWorld.Buildings, position, _tileSize, x, y, StationReach.StructureTiles))
        {
            return GuildVaultResult.OutOfReach;
        }

        if (ticket.Action == GuildVaultAction.Open)
        {
            this.Opened?.Invoke(ticket.ConnectionId);
            return GuildVaultResult.Ok;
        }

        // _isBagLocked: a trade, a duel or an earlier vault commit. OwesSave: this hold would split a save from its pair.
        if (_isBagLocked(ticket.ConnectionId) || _persistence.OwesSave(ticket.CharacterId))
        {
            return GuildVaultResult.Unavailable;
        }

        if (_settlement.SaveExchangesFirstAsync(ticket.CharacterId) is { } saveFirst)
        {
            ticket.SaveFirst = saveFirst;
            return GuildVaultResult.Ok;
        }

        InventoryContainer bag = state.Inventory;
        ItemRules rules = _tables.ItemRules;
        Span<ItemSlot> vaultBefore = stackalloc ItemSlot[ticket.Vault.Length];
        ticket.Vault.CopyTo(vaultBefore);
        ItemSlot[] bagBefore = bag.Slots.ToArray();

        switch (ticket.Action)
        {
            case GuildVaultAction.Deposit:
                {
                    if (ticket.BagSlot < 0 || ticket.BagSlot >= Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity) ||
                        ticket.VaultSlot >= ticket.Capacity)
                    {
                        return GuildVaultResult.Invalid;
                    }

                    ItemSlot source = bag.GetSlot(ticket.BagSlot);
                    if (source.IsEmpty || source.ItemId > ushort.MaxValue || (ticket.ExpectedItemId != 0 && source.ItemId != ticket.ExpectedItemId))
                    {
                        return GuildVaultResult.SlotChanged;
                    }

                    ticket.Moved = GuildVaultRules.Deposit(
                        bag, ticket.Vault, ticket.Capacity, ticket.BagSlot, ticket.VaultSlot, ticket.Quantity, rules.GetMaxStackSize((ushort)source.ItemId));
                    if (ticket.Moved.IsEmpty)
                    {
                        return GuildVaultResult.VaultFull;
                    }

                    break;
                }

            case GuildVaultAction.Withdraw:
                {
                    if (ticket.VaultSlot < 0 || ticket.VaultSlot >= ticket.Vault.Length)
                    {
                        return GuildVaultResult.Invalid;
                    }

                    ItemSlot source = ticket.Vault[ticket.VaultSlot];
                    if (source.IsEmpty || (ticket.ExpectedItemId != 0 && source.ItemId != ticket.ExpectedItemId))
                    {
                        return GuildVaultResult.SlotChanged;
                    }

                    ticket.Moved = GuildVaultRules.Take(ticket.Vault, ticket.VaultSlot, ticket.Quantity);
                    ItemSlot moved = ticket.Moved;
                    if (StackTransfer.PutInBag(Copy(bag), in moved, ticket.BagSlot, rules.GetMaxStackSize((ushort)moved.ItemId)) > 0)
                    {
                        return GuildVaultResult.BagFull;
                    }

                    break;
                }

            case GuildVaultAction.Donate:
                if (ticket.Gold <= 0)
                {
                    return GuildVaultResult.Invalid;
                }

                if (!state.Wallet.TrySpend(CurrencyKind.Gold, ticket.Gold, CurrencyReason.GuildDonation, _clock.CurrentTick).IsOk)
                {
                    return GuildVaultResult.NotEnoughGold;
                }

                _settlement.KeepGoldRoom(state, ticket.Gold);
                _replicator.StageWallet(state);
                break;

            case GuildVaultAction.Open:
            default:
                return GuildVaultResult.Invalid;
        }

        for (int i = 0; i < ticket.Vault.Length; i++)
        {
            if (ticket.Vault[i] != vaultBefore[i])
            {
                ticket.Changed.Add(new GuildVaultSlotRecord((byte)i, ticket.Vault[i]));
            }
        }

        ticket.PriorWrites = _settlement.HoldAsync(ticket.CharacterId);
        if (ticket.Action == GuildVaultAction.Withdraw)
        {
            // The record holds the stack; the live bag gets it only once the commit is known.
            ticket.Character = _settlement.BuildRecord(state, ticket.Moved, ticket.BagSlot, gold: 0L);
        }
        else
        {
            ticket.Character = _persistence.BuildRecord(state, serializeInventory: true);
            _ = _replicator.Stage(state, bagBefore);
            _markInventoryDirty(state);
        }

        return GuildVaultResult.Ok;
    }

    private void CompleteLocked(GuildVaultTicket ticket, bool committed)
    {
        bool toBag = ticket.Action == (committed ? GuildVaultAction.Withdraw : GuildVaultAction.Deposit);
        long refund = !committed && ticket.Action == GuildVaultAction.Donate ? ticket.Gold : 0L;
        _settlement.Settle(ticket.CharacterId, toBag ? ticket.Moved : ItemSlot.Empty, ticket.BagSlot, refund, CurrencyReason.Refund);
    }
}
