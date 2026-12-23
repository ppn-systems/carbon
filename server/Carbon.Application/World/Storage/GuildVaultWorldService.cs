// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Economy.Currency;
using Carbon.Economy.Vault;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Storage;

/// <summary>
/// The world half of the guild vault (ADR-085). Prepare (tick) takes from the player only what leaves them (a deposited
/// stack, donated gold), holds their saves and builds the record the vault transaction writes; a withdrawn stack is in
/// that record but not yet in the live bag. Complete (tick) gives it, or returns what did not move. So the live bag never
/// holds more than the truth. Everything but the submits runs under the world lock.
/// </summary>
internal sealed class GuildVaultWorldService
{
    private static readonly Lazy<(int X, int Y)> s_tile = new(ReadSkyhavenTile);

    private readonly WorldCommandQueue _commands = new();
    private readonly ConcurrentQueue<(GuildVaultTicket Ticket, bool Committed, TaskCompletionSource Done)> _completions = new();
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly CharacterPersistenceService _persistence;
    private readonly CharacterWriteLedger _writes;
    private readonly OutboundTickBuffer _outbound;
    private readonly GroundLootService _groundLoot;
    private readonly Func<ItemRules> _itemRules;
    private readonly Action<PlayerState> _markInventoryDirty;
    private readonly Func<ulong, bool> _isBagLocked;
    private readonly Func<ulong> _currentTick;
    private readonly float _tileSize;
    private readonly bool _hasChest;
    private volatile bool _closed;

    public GuildVaultWorldService(
        string worldId,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        float tileSize,
        CharacterPersistenceService persistence,
        CharacterWriteLedger writes,
        OutboundTickBuffer outbound,
        GroundLootService groundLoot,
        Func<ItemRules> itemRules,
        Action<PlayerState> markInventoryDirty,
        Func<ulong, bool> isBagLocked,
        Func<ulong> currentTick)
    {
        _hasChest = string.Equals(worldId, GuildVaultSite.WorldId, StringComparison.OrdinalIgnoreCase);
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _tileSize = tileSize;
        _persistence = persistence;
        _writes = writes;
        _outbound = outbound;
        _groundLoot = groundLoot;
        _itemRules = itemRules;
        _markInventoryDirty = markInventoryDirty;
        _isBagLocked = isBagLocked;
        _currentTick = currentTick;
        _execute = this.Execute;
    }

    /// <summary>Gets the tile of the guild chest in Skyhaven.</summary>
    public static (int X, int Y) ChestTile => s_tile.Value;

    /// <summary>Gets whether the tile is this world's guild chest (it is not an ordinary storage chest).</summary>
    public bool IsGuildChest(int tileX, int tileY) => _hasChest && (tileX, tileY) == ChestTile;

    /// <summary>Gets whether a vault operation of this player is waiting for its commit. Call under the world lock.</summary>
    public bool IsBusy(ulong connectionId) =>
        _players.TryGetByConnection(connectionId, out PlayerState? state) && _persistence.IsHeld(state.SourceCharacter.Id);

    public async ValueTask PrepareAsync(GuildVaultTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        WorldCommandKind kind = WorldCommandKind.GuildVaultOpen + (byte)ticket.Action;
        WorldMutationOutcome outcome = await _commands.SubmitTargetedAsync(kind, ticket.ConnectionId, 0UL, ticket).ConfigureAwait(false);
        if (outcome.Status != OpStatus.Ok)
        {
            ticket.Result = GuildVaultResult.Unavailable;
        }
    }

    public ValueTask CompleteAsync(GuildVaultTicket ticket, bool committed)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (_closed)
        {
            // No more ticks: the database already holds the outcome and held records are never saved over it.
            done.SetResult();
        }
        else
        {
            _completions.Enqueue((ticket, committed, done));
        }

        return new ValueTask(done.Task);
    }

    /// <summary>Runs queued vault steps. Call on the tick, under the world lock.</summary>
    public void DrainLocked()
    {
        while (_completions.TryDequeue(out (GuildVaultTicket Ticket, bool Committed, TaskCompletionSource Done) step))
        {
            this.CompleteLocked(step.Ticket, step.Committed);
            step.Done.SetResult();
        }

        _commands.Drain(_execute);
    }

    /// <summary>Shutdown: refuses waiting requests and finishes waiting completions. Call under the world lock.</summary>
    public void CloseLocked()
    {
        _closed = true;
        _commands.FailAll(OpStatus.Conflict);
        this.DrainLocked();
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

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        GuildVaultTicket ticket = (GuildVaultTicket)command.Payload!;
        ticket.Result = this.PrepareLocked(ticket);
        return new WorldMutationOutcome(OpStatus.Ok, 0);
    }

    private GuildVaultResult PrepareLocked(GuildVaultTicket ticket)
    {
        if (!_players.TryGetByConnection(ticket.ConnectionId, out PlayerState? state) || state.IsDead ||
            state.SourceCharacter.Id != ticket.CharacterId || !_simulation.Entities.HasTransform(state.Entity))
        {
            return GuildVaultResult.Unavailable;
        }

        (int x, int y) = ChestTile;
        if (!_hasChest ||
            !StationReach.CanReachTile(_chunkWorld.Buildings, _simulation.Entities.GetTransform(state.Entity).Position, _tileSize, x, y, StationReach.StructureTiles))
        {
            return GuildVaultResult.OutOfReach;
        }

        if (ticket.Action == GuildVaultAction.Open)
        {
            return GuildVaultResult.Ok;
        }

        // _isBagLocked: a trade, a duel or an earlier vault commit. OwesSave: this hold would split a save from its pair.
        if (_isBagLocked(ticket.ConnectionId) || _persistence.OwesSave(ticket.CharacterId))
        {
            return GuildVaultResult.Unavailable;
        }

        InventoryContainer bag = state.Inventory;
        ItemRules rules = _itemRules();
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
                    if (GuildVaultRules.PutInBag(Copy(bag), in moved, ticket.BagSlot, rules.GetMaxStackSize((ushort)moved.ItemId)) > 0)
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

                if (!state.Wallet.TrySpend(CurrencyKind.Gold, ticket.Gold, CurrencyReason.GuildDonation, _currentTick()).IsOk)
                {
                    return GuildVaultResult.NotEnoughGold;
                }

                this.QueueWallet(state);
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

        _persistence.Hold(ticket.CharacterId);
        ticket.PriorWrites = _writes.WhenIdleAsync(ticket.CharacterId);
        if (ticket.Action == GuildVaultAction.Withdraw)
        {
            // The record holds the stack; the live bag gets it only once the commit is known.
            ItemSlot moved = ticket.Moved;
            _ = GuildVaultRules.PutInBag(bag, in moved, ticket.BagSlot, rules.GetMaxStackSize((ushort)moved.ItemId));
            ticket.Character = _persistence.BuildRecord(state, serializeInventory: true);
            for (int i = 0; i < bagBefore.Length; i++)
            {
                bag.SetSlot(i, bagBefore[i]);
            }
        }
        else
        {
            ticket.Character = _persistence.BuildRecord(state, serializeInventory: true);
            this.QueueBagChanges(ticket.ConnectionId, bagBefore, bag);
            _markInventoryDirty(state);
        }

        return GuildVaultResult.Ok;
    }

    private void CompleteLocked(GuildVaultTicket ticket, bool committed)
    {
        _persistence.Unhold(ticket.CharacterId);
        bool toBag = ticket.Action == (committed ? GuildVaultAction.Withdraw : GuildVaultAction.Deposit);
        bool refund = !committed && ticket.Action == GuildVaultAction.Donate;

        PlayerState? state = null;
        foreach (PlayerState candidate in _players.Values)
        {
            if (candidate.SourceCharacter.Id == ticket.CharacterId)
            {
                state = candidate;
                break;
            }
        }

        if (state is not null)
        {
            if (refund && state.Wallet.TryCredit(CurrencyKind.Gold, ticket.Gold, CurrencyReason.Refund, _currentTick()).IsOk)
            {
                this.QueueWallet(state);
            }

            if (toBag)
            {
                ItemSlot[] before = state.Inventory.Slots.ToArray();
                Vector2 position = _simulation.Entities.HasTransform(state.Entity)
                    ? _simulation.Entities.GetTransform(state.Entity).Position
                    : new Vector2(state.SourceCharacter.PositionX, state.SourceCharacter.PositionY);
                this.Give(state.Inventory, ticket, position);
                this.QueueBagChanges(state.Session.ConnectionId, before, state.Inventory);
            }

            _markInventoryDirty(state);
            return;
        }

        if (toBag || refund)
        {
            _ = _persistence.TryPatchPending(ticket.CharacterId, record => this.Patch(record, ticket, toBag, refund));
        }
    }

    private CharacterRecord Patch(CharacterRecord record, GuildVaultTicket ticket, bool toBag, bool refund)
    {
        if (refund)
        {
            record = record with { Gold = record.Gold + ticket.Gold };
        }

        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        if (toBag && InventoryBinaryCodec.TryDeserializeInto(record.InventoryBlob, bag))
        {
            this.Give(bag, ticket, new Vector2(record.PositionX, record.PositionY));
            record = record with { InventoryBlob = InventoryBinaryCodec.Serialize(bag) };
        }

        return record;
    }

    /// <summary>Puts the moved stack in the bag; what no longer fits drops at the owner's feet.</summary>
    private void Give(InventoryContainer bag, GuildVaultTicket ticket, Vector2 position)
    {
        ItemSlot moved = ticket.Moved;
        int left = GuildVaultRules.PutInBag(bag, in moved, ticket.BagSlot, _itemRules().GetMaxStackSize((ushort)moved.ItemId));
        if (left > 0)
        {
            ItemSlot rest = moved with { Quantity = left };
            _groundLoot.Spawn(position, in rest);
        }
    }

    private void QueueWallet(PlayerState state) =>
        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(state.Session.ConnectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));

    private void QueueBagChanges(ulong connectionId, ItemSlot[] before, InventoryContainer bag)
    {
        ReadOnlySpan<ItemSlot> after = bag.Slots;
        for (int i = 0; i < before.Length; i++)
        {
            if (before[i] != after[i])
            {
                _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, (ushort)i, after[i]));
            }
        }
    }
}
