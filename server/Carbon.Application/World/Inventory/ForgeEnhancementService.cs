// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Deeds;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Quests;
using Carbon.Simulation.World;
using Carbon.Economy.Enhancement;
using System;

namespace Carbon.Application.World.Inventory;

/// <summary>One enhancement attempt at a forge (ADR-024), with the news of a great success or a broken item.</summary>
internal sealed class ForgeEnhancementService
{
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly InventoryService _inventory;
    private readonly PlayerUpdateReplicator _updates;
    private readonly OutboundTickBuffer _outbound;
    private readonly BagReplicator _replicator;
    private readonly WorldTables _tables;
    private readonly CharacterProgressionService _progression;
    private readonly ICharacterChanges _changes;
    private readonly PowerAwardService _power;
    private readonly PlayerDeeds _deeds;

    /// <summary>Initializes a new instance of the <see cref="ForgeEnhancementService"/> class.</summary>
    public ForgeEnhancementService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        InventoryService inventory,
        PlayerUpdateReplicator updates,
        OutboundTickBuffer outbound,
        BagReplicator replicator,
        WorldTables tables,
        CharacterProgressionService progression,
        ICharacterChanges changes,
        PowerAwardService power,
        PlayerDeeds deeds)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _inventory = inventory;
        _updates = updates;
        _outbound = outbound;
        _replicator = replicator;
        _tables = tables;
        _progression = progression;
        _changes = changes;
        _power = power;
        _deeds = deeds;
    }

    /// <summary>
    /// Runs one forge enhancement attempt (ADR-024): <see cref="OpStatus.Ok"/> with a packed
    /// <see cref="ForgeEnhancementReceipt"/> once it ran, or why nothing was spent. Called by the tick (ADR-017) and tests.
    /// </summary>
    public WorldMutationOutcome TryEnhanceInventoryItem(ulong connectionId, ushort slotIndex, ushort protectionItemId, uint deterministicRollSeed = 0U)
    {
        ForgeAttempt attempt;

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_simulation.Entities.HasTransform(state.Entity))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0U);
            }

            Vector2 playerPos = _simulation.Entities.GetTransform(state.Entity).Position;
            Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
            state.Inventory.Slots.CopyTo(before);
            OpStatus status = _inventory.Upgrade(
                state, slotIndex, protectionItemId, playerPos, deterministicRollSeed, out attempt, out uint experience);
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
            bool announce = _tables.ItemRules.Enhancement.IsAnnounced(attempt.Outcome, attempt.NewLevel);
            byte announceLevel = attempt.IsDestroyed ? attempt.PreviousLevel : attempt.NewLevel;

            _ = _replicator.Stage(state, before);
            _updates.StageStats(state, leveledUp: state.HasLeveledUpPending);
            if (equipmentVisible)
            {
                _updates.StageEquipment(state, playerPos);
            }

            if (attempt.GoldSpent > 0L)
            {
                _replicator.StageWallet(state);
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

        return new WorldMutationOutcome(OpStatus.Ok, new ForgeEnhancementReceipt(attempt.Outcome, (ushort)attempt.ItemId, attempt.PreviousLevel, attempt.NewLevel, attempt.ProtectionConsumed).Pack());
    }
}
