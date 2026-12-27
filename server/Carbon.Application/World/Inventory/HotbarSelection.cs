// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Fishing;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Inventory;

/// <summary>Taking another hotbar slot in the hand.</summary>
internal sealed class HotbarSelection(
    Lock gate, PlayerRegistry players, CharacterProgressionService progression, ICharacterChanges changes,
    PlayerUpdateReplicator updates, WorldSimulation simulation, FishingLines fishingLines)
    : IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.SelectHotbarSlot];

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command)
    {
        byte slotIndex = (byte)command.Arg0;
        if (slotIndex >= PlayerInventoryLayout.HotbarCount)
        {
            return new WorldMutationOutcome(OpStatus.Invalid, 0U);
        }

        lock (gate)
        {
            if (!players.TryGetByConnection(command.ConnectionId, out PlayerState? state) || state.IsDead)
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0U);
            }

            if (state.Session.SelectedHotbarSlot != slotIndex)
            {
                fishingLines.EndLocked(state, FishingPhase.Cancelled);
            }

            progression.RecomputeDerivedStats(state, slotIndex);
            changes.MarkDirty(state, inventoryChanged: false);

            updates.StageStats(state, leveledUp: false);
            if (simulation.Entities.HasTransform(state.Entity))
            {
                updates.StageEquipment(state, simulation.Entities.GetTransform(state.Entity).Position);
            }
        }

        return new WorldMutationOutcome(OpStatus.Ok, 0U);
    }
}
