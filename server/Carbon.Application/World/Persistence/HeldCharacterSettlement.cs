// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Economy.Currency;
using Carbon.Economy.Vault;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// The held-character steps shared by the guild vault and the auction house (ADR-085 D5, ADR-086 D7). What leaves a player
/// is applied on the tick before the commit; what they receive is in the committed record only, and reaches the live bag and
/// wallet here once the outcome is known. Gold that may still come in or back keeps its room in the wallet until then.
/// Called only under the world lock.
/// </summary>
internal sealed partial class HeldCharacterSettlement
{
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly CharacterPersistenceService _persistence;
    private readonly CharacterWriteLedger _writes;
    private readonly OutboundTickBuffer _outbound;
    private readonly GroundLootService _groundLoot;
    private readonly WorldTables _tables;
    private readonly Action<PlayerState> _markInventoryDirty;
    private readonly Func<ulong> _currentTick;
    private readonly Func<Guid, Task> _saveHarvest;
    private readonly Func<Task> _saveExchanges;

    /// <summary>Gold room kept per held character; it outlives the wallet, which is rebuilt when the player enters again.</summary>
    private readonly Dictionary<Guid, long> _goldRoom = [];

    public HeldCharacterSettlement(
        PlayerRegistry players,
        WorldSimulation simulation,
        CharacterPersistenceService persistence,
        CharacterWriteLedger writes,
        OutboundTickBuffer outbound,
        GroundLootService groundLoot,
        WorldTables tables,
        Action<PlayerState> markInventoryDirty,
        Func<ulong> currentTick,
        Func<Guid, Task> saveHarvest,
        Func<Task> saveExchanges)
    {
        _players = players;
        _simulation = simulation;
        _persistence = persistence;
        _writes = writes;
        _outbound = outbound;
        _groundLoot = groundLoot;
        _tables = tables;
        _markInventoryDirty = markInventoryDirty;
        _currentTick = currentTick;
        _saveHarvest = saveHarvest;
        _saveExchanges = saveExchanges;
    }

    /// <summary>
    /// Gets the save a commit has to wait for before it may change the bag, or null: the commit writes the bag alone, so
    /// what the character exchanged items with is saved together with it first.
    /// </summary>
    public Task? SaveExchangesFirstAsync(Guid characterId) => _persistence.OwesExchange(characterId) ? _saveExchanges() : null;

    /// <summary>Holds the character's saves and gets the older saves the commit must wait for.</summary>
    public Task HoldAsync(Guid characterId)
    {
        // Asked first, so the plots of an unsaved harvest are written before the commit writes the bag with its crop.
        Task harvest = _saveHarvest(characterId);
        _persistence.Hold(characterId);
        Task writes = _writes.WhenIdleAsync(characterId);
        return harvest.IsCompleted ? writes : Task.WhenAll(harvest, writes);
    }

    /// <summary>Builds the record as it will be once <paramref name="stack"/> and <paramref name="gold"/> are received.</summary>
    public CharacterRecord BuildRecord(PlayerState state, ItemSlot stack, int bagSlot, long gold)
    {
        InventoryContainer bag = state.Inventory;
        ItemSlot[]? before = null;
        if (!stack.IsEmpty)
        {
            before = bag.Slots.ToArray();
            _ = GuildVaultRules.PutInBag(bag, in stack, bagSlot, _tables.ItemRules.GetMaxStackSize((ushort)stack.ItemId));
        }

        CharacterRecord record = _persistence.BuildRecord(state, serializeInventory: true);
        if (before is not null)
        {
            for (int i = 0; i < before.Length; i++)
            {
                bag.SetSlot(i, before[i]);
            }
        }

        return gold == 0L ? record : record with { Gold = record.Gold + gold };
    }

    /// <summary>
    /// Keeps room in the wallet for the gold the held request may still give: what it brings in, or what it took and gives
    /// back when the commit fails. Call once the gold to give back has been spent.
    /// </summary>
    public void KeepGoldRoom(PlayerState state, long gold)
    {
        if (gold > 0L)
        {
            _goldRoom[state.SourceCharacter.Id] = gold;
            state.Wallet.ReserveGold(gold);
        }
    }

    /// <summary>
    /// Puts the kept room back on the new wallet of a character that left and entered again while held. Call on entry.
    /// </summary>
    public void RestoreGoldRoom(PlayerState state)
    {
        if (_goldRoom.TryGetValue(state.SourceCharacter.Id, out long gold))
        {
            state.Wallet.ReserveGold(gold);
        }
    }

    /// <summary>Releases the hold and gives the character a stack and gold, live or in the record waiting to be saved.</summary>
    public void Settle(Guid characterId, ItemSlot stack, int bagSlot, long gold, CurrencyReason reason, ulong counterparty = 0UL)
    {
        _persistence.Unhold(characterId);
        bool keptRoom = _goldRoom.Remove(characterId);

        PlayerState? state = null;
        foreach (PlayerState candidate in _players.Values)
        {
            if (candidate.SourceCharacter.Id == characterId)
            {
                state = candidate;
                break;
            }
        }

        if (state is not null)
        {
            if (keptRoom)
            {
                state.Wallet.ReserveGold(0L);
            }

            if (gold > 0L && state.Wallet.TryCredit(CurrencyKind.Gold, gold, reason, _currentTick(), counterparty).IsOk)
            {
                this.QueueWallet(state);
            }

            if (!stack.IsEmpty)
            {
                ItemSlot[] before = state.Inventory.Slots.ToArray();
                Vector2 position = _simulation.Entities.HasTransform(state.Entity)
                    ? _simulation.Entities.GetTransform(state.Entity).Position
                    : new Vector2(state.SourceCharacter.PositionX, state.SourceCharacter.PositionY);
                this.Give(state.Inventory, stack, bagSlot, position);
                this.QueueBagChanges(state.Session.ConnectionId, before, state.Inventory);
            }

            _markInventoryDirty(state);
            return;
        }

        if (!stack.IsEmpty || gold > 0L)
        {
            _ = _persistence.TryPatchPending(characterId, record => this.Patch(record, stack, bagSlot, gold));
        }
    }

    public void QueueWallet(PlayerState state) =>
        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(state.Session.ConnectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));

    public void QueueBagChanges(ulong connectionId, ItemSlot[] before, InventoryContainer bag)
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

    private CharacterRecord Patch(CharacterRecord record, ItemSlot stack, int bagSlot, long gold)
    {
        record = record with { Gold = record.Gold + gold };
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        if (!stack.IsEmpty && InventoryBinaryCodec.TryDeserializeInto(record.InventoryBlob, bag))
        {
            this.Give(bag, stack, bagSlot, new Vector2(record.PositionX, record.PositionY));
            record = record with { InventoryBlob = InventoryBinaryCodec.Serialize(bag) };
        }

        return record;
    }

    /// <summary>Puts the stack in the bag; what no longer fits drops at the owner's feet.</summary>
    private void Give(InventoryContainer bag, ItemSlot stack, int bagSlot, Vector2 position)
    {
        int left = GuildVaultRules.PutInBag(bag, in stack, bagSlot, _tables.ItemRules.GetMaxStackSize((ushort)stack.ItemId));
        if (left > 0)
        {
            ItemSlot rest = stack with { Quantity = left };
            _groundLoot.Spawn(position, in rest);
        }
    }
}
