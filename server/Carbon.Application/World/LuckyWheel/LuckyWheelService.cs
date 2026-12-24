// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.LuckyWheel;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.LuckyWheel;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.LuckyWheel;

/// <summary>
/// The lucky wheel of one world (ADR-082): the spins waiting for the tick, how many each connection has waiting, and the
/// spin itself, from ticket to prize.
/// </summary>
internal sealed class LuckyWheelService
{
    private readonly ConcurrentQueue<PendingLuckyWheelSpin> _luckyWheelSpins = new();
    private readonly ConcurrentDictionary<ulong, int> _pendingLuckyWheelByConnection = new();
    private ulong _luckyWheelSpinNonce;

    /// <summary>The most slot changes held on the stack for an immediate reply.</summary>
    private const int StackSlotCap = 16;

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly NpcCatalog _npcs;
    private readonly Func<ItemRules> _itemRules;
    private readonly Func<GameEconomy?> _economy;
    private readonly GameplayEntropy _entropy;
    private readonly OutboundTickBuffer _outbound;
    private readonly ICommerceOutboundSink _outboundSink;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private readonly IBagLocks _bags;
    private readonly ISlotSender _slots;
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _changedSlots = new(8);

    public LuckyWheelService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        NpcCatalog npcs,
        Func<ItemRules> itemRules,
        Func<GameEconomy?> economy,
        GameplayEntropy entropy,
        OutboundTickBuffer outbound,
        ICommerceOutboundSink outboundSink,
        IWorldClock clock,
        ICharacterChanges characters,
        IBagLocks bags,
        ISlotSender slots)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _npcs = npcs;
        _itemRules = itemRules;
        _economy = economy;
        _entropy = entropy;
        _outbound = outbound;
        _outboundSink = outboundSink;
        _clock = clock;
        _characters = characters;
        _bags = bags;
        _slots = slots;
    }

    /// <summary>Queues a spin for the next tick.</summary>
    public ValueTask<LuckyWheelSpinReceipt> SubmitLuckyWheelSpinAsync(ulong connectionId, ulong npcNetworkId, byte spinCount)
    {
        int pending = _pendingLuckyWheelByConnection.AddOrUpdate(connectionId, 1, static (_, count) => count + 1);
        if (pending > WorldCommandQueue.MaxPendingPerConnection)
        {
            this.ReleaseLuckyWheelSlot(connectionId);
            return ValueTask.FromResult(LuckyWheelSpinReceipt.Refused(OpStatus.RateLimited, LuckyWheelError.InvalidRequest));
        }

        PendingLuckyWheelSpin request = new(connectionId, npcNetworkId, spinCount);
        _luckyWheelSpins.Enqueue(request);
        return new ValueTask<LuckyWheelSpinReceipt>(request.Completion.Task);
    }

    /// <summary>
    /// Executes a <c>1x</c> or <c>10x</c> Lucky Wheel spin synchronously (ADR-082). Used by tests; network handlers
    /// submit through <see cref="SubmitLuckyWheelSpinAsync"/> so execution runs inside the world tick (ADR-017).
    /// </summary>
    internal LuckyWheelSpinReceipt TrySpinLuckyWheel(ulong connectionId, ulong npcNetworkId, byte spinCount)
    {
        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> slotBuffer = new(stackalloc (ushort, ItemSlot)[StackSlotCap]);
        bool dispatchImmediate = false;
        bool walletChanged = false;
        long gold = 0L;
        long diamonds = 0L;
        ulong walletSequence = 0UL;
        LuckyWheelSpinReceipt receipt;

        try
        {
            lock (_gate)
            {
                receipt = this.ExecuteLuckyWheelSpinLocked(
                    connectionId,
                    npcNetworkId,
                    spinCount,
                    stageToTickOutbound: _clock.IsDrainingCommands,
                    ref slotBuffer,
                    out dispatchImmediate,
                    out walletChanged,
                    out gold,
                    out diamonds,
                    out walletSequence);
            }

            if (dispatchImmediate)
            {
                if (slotBuffer.Count > 0)
                {
                    _slots.SendSlots(connectionId, slotBuffer.Items);
                }

                if (walletChanged)
                {
                    _outboundSink.SendWalletSync(connectionId, gold, diamonds, walletSequence);
                }
            }

            return receipt;
        }
        finally
        {
            slotBuffer.Dispose();
        }
    }

    public void DrainSpinsLocked()
    {
        int budget = _luckyWheelSpins.Count;
        if (budget == 0)
        {
            return;
        }

        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> unusedBuffer = default;
        for (int i = 0; i < budget && _luckyWheelSpins.TryDequeue(out PendingLuckyWheelSpin? pending); i++)
        {
            this.ReleaseLuckyWheelSlot(pending.ConnectionId);
            try
            {
                LuckyWheelSpinReceipt receipt = this.ExecuteLuckyWheelSpinLocked(
                    pending.ConnectionId,
                    pending.NpcNetworkId,
                    pending.SpinCount,
                    stageToTickOutbound: true,
                    ref unusedBuffer,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _);
                _ = pending.Completion.TrySetResult(receipt);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _ = pending.Completion.TrySetException(ex);
            }
        }
    }

    public void FailPendingSpins()
    {
        while (_luckyWheelSpins.TryDequeue(out PendingLuckyWheelSpin? pending))
        {
            this.ReleaseLuckyWheelSlot(pending.ConnectionId);
            _ = pending.Completion.TrySetResult(LuckyWheelSpinReceipt.Refused(OpStatus.Conflict, LuckyWheelError.InvalidRequest));
        }
    }

    private LuckyWheelSpinReceipt ExecuteLuckyWheelSpinLocked(
        ulong connectionId,
        ulong npcNetworkId,
        byte spinCount,
        bool stageToTickOutbound,
        ref PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> immediateSlots,
        out bool dispatchImmediate,
        out bool walletChanged,
        out long gold,
        out long diamonds,
        out ulong walletSequence)
    {
        dispatchImmediate = false;
        walletChanged = false;
        gold = 0L;
        diamonds = 0L;
        walletSequence = 0UL;

        if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
            state.IsDead ||
            !_simulation.Entities.IsAlive(state.Entity) ||
            !_simulation.Entities.HasTransform(state.Entity))
        {
            return LuckyWheelSpinReceipt.Refused(OpStatus.Forbidden, LuckyWheelError.InvalidRequest);
        }

        if (_bags.IsBagLocked(connectionId))
        {
            return LuckyWheelSpinReceipt.Refused(OpStatus.Forbidden, LuckyWheelError.BagFrozen);
        }

        LuckyWheelTable table = _itemRules().LuckyWheel;
        LuckyWheelOddsTable? odds = _economy()?.LuckyWheelOdds;
        if (!table.IsConfigured || odds is null || !odds.IsConfigured || odds.WedgeCount != table.Wedges.Length)
        {
            return LuckyWheelSpinReceipt.Refused(OpStatus.NotFound, LuckyWheelError.NotConfigured);
        }

        if (!table.TryGetTicketCost(spinCount, out int ticketCost))
        {
            return LuckyWheelSpinReceipt.Refused(OpStatus.Invalid, LuckyWheelError.InvalidRequest);
        }

        if (!_actorsByNetworkId.TryGetValue(npcNetworkId, out NpcActorProfile npcMeta) ||
            npcMeta.Kind != EntityKind.Npc ||
            (_npcs.GetSpec(npcMeta.ArchetypeId).Capabilities & NpcCapabilities.LuckyWheel) == 0)
        {
            return LuckyWheelSpinReceipt.Refused(OpStatus.Invalid, LuckyWheelError.InvalidRequest);
        }

        if (!_simulation.TryGetEntityByNetworkId(npcNetworkId, out Entity npcEntity) ||
            !_simulation.Entities.HasTransform(npcEntity))
        {
            return LuckyWheelSpinReceipt.Refused(OpStatus.NotFound, LuckyWheelError.OutOfRange);
        }

        Vector2 playerPos = _simulation.Entities.GetTransform(state.Entity).Position;
        Vector2 npcPos = _simulation.Entities.GetTransform(npcEntity).Position;
        if (Vector2.DistanceSquared(playerPos, npcPos) > EconomyService.VendorRangeSq)
        {
            return LuckyWheelSpinReceipt.Refused(OpStatus.OutOfRange, LuckyWheelError.OutOfRange);
        }

        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        Span<ItemSlot> draftBuffer = stackalloc ItemSlot[bagLimit];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, draftBuffer, bagLimit);

        if (!state.IsCreative)
        {
            if (draft.Count(table.TicketItemId) < ticketCost)
            {
                return LuckyWheelSpinReceipt.Refused(OpStatus.Conflict, LuckyWheelError.InsufficientTickets);
            }

            _ = draft.Remove(table.TicketItemId, ticketCost);
        }

        // Pre-roll capacity guarantee (ADR-026 + ADR-082 D4): every item wedge has Amount <= MaxStack, so each spin
        // consumes at most one empty bag slot. Checking empty slots after ticket deduction guarantees 100% of possible
        // roll combinations fit with zero rerolling, zero bias, and zero ground spillover.
        int freeSlots = 0;
        ReadOnlySpan<ItemSlot> stagedSlots = draft.Slots;
        for (int i = 0; i < stagedSlots.Length; i++)
        {
            if (stagedSlots[i].IsEmpty)
            {
                freeSlots++;
            }
        }

        if (freeSlots < spinCount)
        {
            return LuckyWheelSpinReceipt.Refused(OpStatus.InventoryFull, LuckyWheelError.InventoryFull);
        }

        if (table.MaxGoldPerSpin > 0 && !state.Wallet.CanReceive(CurrencyKind.Gold, (long)table.MaxGoldPerSpin * spinCount))
        {
            return LuckyWheelSpinReceipt.Refused(OpStatus.Conflict, LuckyWheelError.WalletCapReached);
        }

        if (table.MaxDiamondsPerSpin > 0 && !state.Wallet.CanReceive(CurrencyKind.Diamond, (long)table.MaxDiamondsPerSpin * spinCount))
        {
            return LuckyWheelSpinReceipt.Refused(OpStatus.Conflict, LuckyWheelError.WalletCapReached);
        }

        Span<ItemSlot> beforeSnap = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(beforeSnap);

        DeterministicRandom random = LuckyWheelRoller.CreateRandom(
            _entropy.KeyAt(_clock.CurrentTick),
            _clock.CurrentTick,
            state.Session.PlayerNetworkId,
            ++_luckyWheelSpinNonce);

        byte[] rolledWedges = new byte[spinCount];
        long awardedGold = 0L;
        long awardedDiamonds = 0L;

        for (int s = 0; s < spinCount; s++)
        {
            LuckyWheelWedge wedge = LuckyWheelRoller.Roll(table, odds, ref random);
            rolledWedges[s] = wedge.Index;
            switch (wedge.RewardKind)
            {
                case LuckyWheelRewardKind.Item:
                    float maxDurability = _itemRules().Items.TryGet(wedge.ItemId, out ItemArchetype? def) ? def.MaxDurability : 0f;
                    int maxStack = _itemRules().GetMaxStackSize(wedge.ItemId);
                    ItemSlot prize = new(wedge.ItemId, wedge.Amount, Durability: maxDurability);
                    _ = draft.Add(in prize, maxStack);
                    break;

                case LuckyWheelRewardKind.Gold:
                    awardedGold += wedge.Amount;
                    break;

                case LuckyWheelRewardKind.Diamond:
                    awardedDiamonds += wedge.Amount;
                    break;

                default:
                    break;
            }
        }

        draft.CommitTo(state.Inventory);
        if (awardedGold > 0L)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Gold, awardedGold, CurrencyReason.LuckyWheel, _clock.CurrentTick);
            walletChanged = true;
        }

        if (awardedDiamonds > 0L)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Diamond, awardedDiamonds, CurrencyReason.LuckyWheel, _clock.CurrentTick);
            walletChanged = true;
        }

        _changedSlots.Clear();
        InventorySlotRules.CollectModifiedSlots(beforeSnap, state.Inventory.Slots, _changedSlots);
        _characters.MarkDirty(state, inventoryChanged: _changedSlots.Count > 0);
        if (walletChanged)
        {
            state.IsPersistenceDirty = true;
            gold = state.Wallet.Gold;
            diamonds = state.Wallet.Diamonds;
            walletSequence = state.Wallet.Sequence;
        }

        if (stageToTickOutbound)
        {
            if (_changedSlots.Count > 0)
            {
                _outbound.StageSlotChanges(connectionId, _changedSlots);
            }

            if (walletChanged)
            {
                _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, gold, diamonds, walletSequence));
            }
        }
        else
        {
            if (_changedSlots.Count > 0)
            {
                immediateSlots.CopyFrom(_changedSlots);
            }

            dispatchImmediate = _changedSlots.Count > 0 || walletChanged;
        }

        return new LuckyWheelSpinReceipt(OpStatus.Ok, LuckyWheelError.None, spinCount, rolledWedges);
    }

    private void ReleaseLuckyWheelSlot(ulong connectionId)
    {
        while (_pendingLuckyWheelByConnection.TryGetValue(connectionId, out int current))
        {
            if (current <= 1)
            {
                if (_pendingLuckyWheelByConnection.TryRemove(new KeyValuePair<ulong, int>(connectionId, current)))
                {
                    return;
                }
            }
            else if (_pendingLuckyWheelByConnection.TryUpdate(connectionId, current - 1, current))
            {
                return;
            }
        }
    }

    private sealed class PendingLuckyWheelSpin(ulong connectionId, ulong npcNetworkId, byte spinCount)
    {
        public ulong ConnectionId { get; } = connectionId;

        public ulong NpcNetworkId { get; } = npcNetworkId;

        public byte SpinCount { get; } = spinCount;

        public TaskCompletionSource<LuckyWheelSpinReceipt> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
