// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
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
using Carbon.Economy.Currency;
using Carbon.Economy.LuckyWheel;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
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

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly NpcCatalog _npcs;
    private readonly WorldTables _tables;
    private readonly GameplayEntropy _entropy;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private readonly BagLocks _bags;
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _changedSlots = new(8);

    public LuckyWheelService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        NpcCatalog npcs,
        WorldTables tables,
        GameplayEntropy entropy,
        OutboundTickBuffer outbound,
        IWorldClock clock,
        ICharacterChanges characters,
        BagLocks bags)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _npcs = npcs;
        _tables = tables;
        _entropy = entropy;
        _outbound = outbound;
        _clock = clock;
        _characters = characters;
        _bags = bags;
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

    public void DrainSpinsLocked()
    {
        int budget = _luckyWheelSpins.Count;
        if (budget == 0)
        {
            return;
        }

        for (int i = 0; i < budget && _luckyWheelSpins.TryDequeue(out PendingLuckyWheelSpin? pending); i++)
        {
            this.ReleaseLuckyWheelSlot(pending.ConnectionId);
            try
            {
                LuckyWheelSpinReceipt receipt = this.ExecuteLuckyWheelSpinLocked(pending.ConnectionId, pending.NpcNetworkId, pending.SpinCount);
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

    private LuckyWheelSpinReceipt ExecuteLuckyWheelSpinLocked(ulong connectionId, ulong npcNetworkId, byte spinCount)
    {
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

        LuckyWheelRefusal priced = LuckyWheelPayment.Quote(_tables.ItemRules, _tables.Economy?.LuckyWheelOdds, spinCount, out LuckyWheelQuote quote);
        if (priced != LuckyWheelRefusal.None)
        {
            return Refused(priced);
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

        Span<ItemSlot> beforeSnap = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(beforeSnap);

        DeterministicRandom random = LuckyWheelRoller.CreateRandom(
            _entropy.KeyAt(_clock.CurrentTick),
            _clock.CurrentTick,
            state.Session.PlayerNetworkId,
            _luckyWheelSpinNonce + 1UL);

        LuckyWheelOutcome outcome = LuckyWheelPayment.Pay(in quote, in draft, state.Wallet, state.IsCreative, ref random);
        if (outcome.Refusal != LuckyWheelRefusal.None)
        {
            return Refused(outcome.Refusal);
        }

        _luckyWheelSpinNonce++;
        draft.CommitTo(state.Inventory);
        bool walletChanged = false;
        if (outcome.Gold > 0L)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Gold, outcome.Gold, CurrencyReason.LuckyWheel, _clock.CurrentTick);
            walletChanged = true;
        }

        if (outcome.Diamonds > 0L)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Diamond, outcome.Diamonds, CurrencyReason.LuckyWheel, _clock.CurrentTick);
            walletChanged = true;
        }

        _changedSlots.Clear();
        InventorySlotRules.CollectModifiedSlots(beforeSnap, state.Inventory.Slots, _changedSlots);
        _characters.MarkDirty(state, inventoryChanged: _changedSlots.Count > 0);
        if (_changedSlots.Count > 0)
        {
            _outbound.StageSlotChanges(connectionId, _changedSlots);
        }

        if (walletChanged)
        {
            state.IsPersistenceDirty = true;
            _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
        }

        return new LuckyWheelSpinReceipt(OpStatus.Ok, LuckyWheelError.None, spinCount, outcome.Wedges);
    }

    private static LuckyWheelSpinReceipt Refused(LuckyWheelRefusal refusal) => refusal switch
    {
        LuckyWheelRefusal.NotConfigured => LuckyWheelSpinReceipt.Refused(OpStatus.NotFound, LuckyWheelError.NotConfigured),
        LuckyWheelRefusal.InvalidSpinCount => LuckyWheelSpinReceipt.Refused(OpStatus.Invalid, LuckyWheelError.InvalidRequest),
        LuckyWheelRefusal.MissingTickets => LuckyWheelSpinReceipt.Refused(OpStatus.Conflict, LuckyWheelError.InsufficientTickets),
        LuckyWheelRefusal.BagFull => LuckyWheelSpinReceipt.Refused(OpStatus.InventoryFull, LuckyWheelError.InventoryFull),
        LuckyWheelRefusal.WalletCapReached => LuckyWheelSpinReceipt.Refused(OpStatus.Conflict, LuckyWheelError.WalletCapReached),
        LuckyWheelRefusal.None or _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "A spin that is not refused has no refusal receipt."),
    };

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
