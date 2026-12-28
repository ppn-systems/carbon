// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Growth;
using Carbon.Progression.Characters;
using Carbon.Simulation.World;
using System;
using System.Threading;

namespace Carbon.Application.World.Progression;

/// <summary>
/// What a player does with their own growth wherever they stand: who may, and how much at once. Each takes the world lock.
/// </summary>
internal sealed class CharacterGrowth(
    Lock gate,
    PlayerRegistry players,
    WorldSimulation simulation,
    AttributeAllocation attributes,
    SkillBar skillBar,
    PlayerUpdateReplicator updates)
{
    /// <summary>Spends unspent points; takes the world lock.</summary>
    public OpStatus TryAllocatePoint(ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount = 1)
    {
        int requested = Math.Clamp((int)amount, 1, 1000);

        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            OpStatus allocStatus = kind switch
            {
                PointAllocationKind.Attribute => attributes.TryAllocate(state, (PrimaryAttributeId)targetId, (ushort)requested),
                // A skill takes no points (ADR-080): it is trained at a Skill Master or learned from a scroll.
                PointAllocationKind.Skill => OpStatus.Forbidden,
                _ => OpStatus.Invalid,
            };
            if (allocStatus != OpStatus.Ok)
            {
                return allocStatus;
            }

            updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;
    }

    /// <summary>Puts a learned skill on the bar, or clears the slot; takes the world lock.</summary>
    public OpStatus TryEquipSkill(ulong connectionId, byte slotIndex, ushort skillId)
    {
        if (slotIndex >= CharacterProgressionState.MaxEquippedSkillSlots)
        {
            return OpStatus.Invalid;
        }

        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            OpStatus equipStatus = skillBar.TryEquip(state, slotIndex, skillId);
            if (equipStatus != OpStatus.Ok)
            {
                return equipStatus;
            }

            updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;
    }
}
