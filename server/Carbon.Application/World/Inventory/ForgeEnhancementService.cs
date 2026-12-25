// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Deeds;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Simulation.World;
using Carbon.Economy.Enhancement;
using Carbon.Application.World.Quests;

namespace Carbon.Application.World.Inventory;

/// <summary>One enhancement attempt at a forge (ADR-024), with the news of a great success or a broken item.</summary>
internal sealed class ForgeEnhancementService
{
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _slotScratch = new(8);

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly InventoryService _inventory;
    private readonly PlayerUpdateReplicator _updates;
    private readonly AreaOfInterest _area;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldOutboundSink _sink;
    private readonly WorldTables _tables;
    private readonly CharacterProgressionService _progression;
    private readonly ICharacterChanges _changes;
    private readonly IWorldClock _clock;
    private readonly PowerAwardService _power;
    private readonly PlayerDeeds _deeds;

    /// <summary>Initializes a new instance of the <see cref="ForgeEnhancementService"/> class.</summary>
    public ForgeEnhancementService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        InventoryService inventory,
        PlayerUpdateReplicator updates,
        AreaOfInterest area,
        OutboundTickBuffer outbound,
        IWorldOutboundSink sink,
        WorldTables tables,
        CharacterProgressionService progression,
        ICharacterChanges changes,
        IWorldClock clock,
        PowerAwardService power,
        PlayerDeeds deeds)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _inventory = inventory;
        _updates = updates;
        _area = area;
        _outbound = outbound;
        _sink = sink;
        _tables = tables;
        _progression = progression;
        _changes = changes;
        _clock = clock;
        _power = power;
        _deeds = deeds;
    }

    /// <summary>
    /// Runs one forge enhancement attempt (ADR-024): <see cref="OpStatus.Ok"/> with a packed
    /// <see cref="ForgeEnhancementReceipt"/> once it ran, or why nothing was spent. Called by the tick (ADR-017) and tests.
    /// </summary>
    public WorldMutationOutcome TryEnhanceInventoryItem(ulong connectionId, ushort slotIndex, ushort protectionItemId, uint deterministicRollSeed = 0U)
    {
        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[PlayerUpdateReplicator.StackCooldownCap]);
        ForgeAttempt attempt;
        EquipmentLook look = default;
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[PlayerUpdateReplicator.StackRecipientCap]);
        PostLockBuffer<ulong> announceBuffer = new(stackalloc ulong[PlayerUpdateReplicator.StackRecipientCap]);
        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> slotBuffer = new(stackalloc (ushort, ItemSlot)[PlayerUpdateReplicator.StackSlotCap]);
        bool walletChanged = false;
        long gold = 0L;
        long diamonds = 0L;
        ulong walletSequence = 0UL;
        bool announce = false;
        string playerName = string.Empty;
        byte announceLevel = 0;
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
                OpStatus status = _inventory.Upgrade(
                    state, slotIndex, protectionItemId, playerPos, deterministicRollSeed, _slotScratch, out attempt, out uint experience);
                if (status != OpStatus.Ok)
                {
                    return new WorldMutationOutcome(status, 0U);
                }

                if (attempt.Outcome == EnhancementOutcome.Success)
                {
                    _deeds.RecordDeed(state, AchievementDeed.ItemEnhanced, attempt.ItemId);
                }

                if (experience > 0U)
                {
                    _power.Grant(state, experience);
                }

                _progression.RecomputeDerivedStats(state);
                _changes.MarkDirty(state, inventoryChanged: true);
                if (attempt.Outcome == EnhancementOutcome.Success)
                {
                    _deeds.RecordQuestDeed(state, PlayerDeed.Enhance, 0U);
                }

                bool equipmentVisible = attempt.Outcome != EnhancementOutcome.NoChange &&
                    (slotIndex >= PlayerInventoryLayout.BagLimit || slotIndex == state.Session.SelectedHotbarSlot);
                walletChanged = attempt.GoldSpent > 0L;
                gold = state.Wallet.Gold;
                diamonds = state.Wallet.Diamonds;
                walletSequence = state.Wallet.Sequence;
                announce = _tables.ItemRules.Enhancement.IsAnnounced(attempt.Outcome, attempt.NewLevel);
                announceLevel = attempt.IsDestroyed ? attempt.PreviousLevel : attempt.NewLevel;

                if (_clock.IsDrainingCommands)
                {
                    _updates.StageSlots(connectionId, _slotScratch);
                    _updates.StageStats(state, leveledUp: state.HasLeveledUpPending);
                    if (equipmentVisible)
                    {
                        _updates.StageEquipment(state, playerPos);
                    }

                    if (walletChanged)
                    {
                        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, gold, diamonds, walletSequence));
                    }

                    if (announce)
                    {
                        int offset = _outbound.Pending.Recipients.Count;
                        foreach (ulong connection in _players.ConnectionIds)
                        {
                            _outbound.Pending.Recipients.Add(connection);
                        }

                        _outbound.Pending.EnhancementAnnouncements.Add(new OutboundEnhancementAnnouncement(
                            offset, _outbound.Pending.Recipients.Count - offset, state.SourceCharacter.Name, (ushort)attempt.ItemId, attempt.Outcome, announceLevel));
                    }
                }
                else
                {
                    statsSnap = _updates.BuildStats(state, clearLevelUpPending: true);
                    _updates.SnapshotCooldowns(state, ref cooldownBuffer);
                    look = EquipmentLook.Of(state, _tables.ItemRules.Enchantments);
                    if (equipmentVisible)
                    {
                        _area.SnapshotNearby(state, ref recipientBuffer);
                    }

                    if (announce)
                    {
                        playerName = state.SourceCharacter.Name;
                        _area.SnapshotEveryone(ref announceBuffer);
                    }

                    slotBuffer.CopyFrom(_slotScratch);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots = slotBuffer.Items;
                _updates.SendSlots(connectionId, slots);

                ReadOnlySpan<CooldownEntry> cooldowns = cooldownBuffer.Items;
                IPlayerStateSink playerSink = _sink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);

                if (recipientBuffer.Count > 0)
                {
                    ReadOnlySpan<ulong> recipients = recipientBuffer.Items;
                    look.SendTo(_sink, recipients);
                }

                if (walletChanged)
                {
                    ICommerceOutboundSink commerceSink = _sink;
                    commerceSink.SendWalletSync(connectionId, gold, diamonds, walletSequence);
                }

                if (announce && announceBuffer.Count > 0)
                {
                    ReadOnlySpan<ulong> announceRecipients = announceBuffer.Items;
                    ICommerceOutboundSink commerceSink = _sink;
                    commerceSink.SendEnhancementAnnouncement(announceRecipients, playerName, (ushort)attempt.ItemId, attempt.Outcome, announceLevel);
                }
            }

            return new WorldMutationOutcome(OpStatus.Ok, new ForgeEnhancementReceipt(attempt.Outcome, (ushort)attempt.ItemId, attempt.PreviousLevel, attempt.NewLevel, attempt.ProtectionConsumed).Pack());
        }
        finally
        {
            cooldownBuffer.Dispose();
            recipientBuffer.Dispose();
            announceBuffer.Dispose();
            slotBuffer.Dispose();
        }
    }
}
