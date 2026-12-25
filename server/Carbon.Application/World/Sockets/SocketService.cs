// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Deeds;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Items.Containers;
using Carbon.Simulation.World;
using Carbon.Economy.Gems;
using Carbon.Application.World.WorldChat;

namespace Carbon.Application.World.Sockets;

/// <summary>Gem sockets at a forge (ADR-093, ADR-099).</summary>
internal sealed class SocketService
{
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _slotScratch = new(8);

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly InventoryService _inventory;
    private readonly PlayerUpdateReplicator _updates;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldOutboundSink _sink;
    private readonly CharacterProgressionService _progression;
    private readonly ICharacterChanges _changes;
    private readonly IWorldClock _clock;
    private readonly PlayerDeeds _deeds;
    private readonly WorldChatService _notices;

    /// <summary>Initializes a new instance of the <see cref="SocketService"/> class.</summary>
    public SocketService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        InventoryService inventory,
        PlayerUpdateReplicator updates,
        OutboundTickBuffer outbound,
        IWorldOutboundSink sink,
        CharacterProgressionService progression,
        ICharacterChanges changes,
        IWorldClock clock,
        PlayerDeeds deeds,
        WorldChatService notices)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _inventory = inventory;
        _updates = updates;
        _outbound = outbound;
        _sink = sink;
        _progression = progression;
        _changes = changes;
        _clock = clock;
        _deeds = deeds;
        _notices = notices;
    }

    /// <summary>
    /// Runs one socket action at a forge (ADR-093, ADR-099). A refusal is <see cref="OpStatus.Conflict"/> (or
    /// <see cref="OpStatus.OutOfRange"/> without a forge) and spends nothing. Synchronous form used by the tick and tests;
    /// handlers use <see cref="AuthoritativeWorld.SubmitSocketItemAsync"/> (ADR-017).
    /// </summary>
    public WorldMutationOutcome TrySocketItem(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex)
    {
        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[PlayerUpdateReplicator.StackCooldownCap]);
        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> slotBuffer = new(stackalloc (ushort, ItemSlot)[PlayerUpdateReplicator.StackSlotCap]);
        long gold = 0L;
        long diamonds = 0L;
        ulong walletSequence = 0UL;
        SocketAttempt attempt;
        bool dispatchImmediate = false;

        try
        {
            lock (_gate)
            {
                if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                    state.IsDead ||
                    !_simulation.Entities.HasTransform(state.Entity))
                {
                    return new WorldMutationOutcome(OpStatus.Forbidden, 0U);
                }

                Vector2 playerPos = _simulation.Entities.GetTransform(state.Entity).Position;
                attempt = _inventory.Socket(state, action, slotIndex, socketIndex, gemSlotIndex, playerPos, _slotScratch);
                if (!attempt.IsOk)
                {
                    return new WorldMutationOutcome(attempt.Error == SocketError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Conflict, 0U);
                }

                _progression.RecomputeDerivedStats(state);
                _changes.MarkDirty(state, inventoryChanged: true);
                gold = state.Wallet.Gold;
                diamonds = state.Wallet.Diamonds;
                walletSequence = state.Wallet.Sequence;

                if (action == SocketAction.Insert)
                {
                    _deeds.RecordDeed(state, AchievementDeed.GemSocketed, attempt.ResultItemId);
                    _deeds.RecordQuestDeed(state, PlayerDeed.Socket, 0U);
                }

                // The cut is the only random result, so the player is told which gem came out.
                if (action == SocketAction.Cut)
                {
                    _notices.QueueSystemNoticeLocked(connectionId, SystemNoticeKind.GemCut, [attempt.ResultItemId.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
                }

                if (_clock.IsDrainingCommands)
                {
                    _updates.StageSlots(connectionId, _slotScratch);
                    _updates.StageStats(state, leveledUp: false);
                    if (attempt.GoldSpent > 0L)
                    {
                        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, gold, diamonds, walletSequence));
                    }
                }
                else
                {
                    statsSnap = _updates.BuildStats(state, clearLevelUpPending: false);
                    _updates.SnapshotCooldowns(state, ref cooldownBuffer);
                    slotBuffer.CopyFrom(_slotScratch);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                _updates.SendSlots(connectionId, slotBuffer.Items);
                IPlayerStateSink playerSink = _sink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldownBuffer.Items);
                if (attempt.GoldSpent > 0L)
                {
                    ICommerceOutboundSink commerceSink = _sink;
                    commerceSink.SendWalletSync(connectionId, gold, diamonds, walletSequence);
                }
            }

            return new WorldMutationOutcome(OpStatus.Ok, attempt.ResultItemId);
        }
        finally
        {
            cooldownBuffer.Dispose();
            slotBuffer.Dispose();
        }
    }
}
