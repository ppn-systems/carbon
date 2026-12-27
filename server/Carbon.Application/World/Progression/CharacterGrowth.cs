// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Growth;
using Carbon.Progression.Actors;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using System;
using System.Threading;

namespace Carbon.Application.World.Progression;

/// <summary>
/// The rules of what a player does with their own growth: who may, how much at once, and which skill master is in reach.
/// Each takes the world lock.
/// </summary>
internal sealed class CharacterGrowth(
    Lock gate,
    PlayerRegistry players,
    WorldSimulation simulation,
    CharacterProgressionService progression,
    PlayerUpdateReplicator updates,
    TimeProvider time,
    NpcReach people)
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
                PointAllocationKind.Attribute => progression.TryAllocateAttribute(state, (PrimaryAttributeId)targetId, (ushort)requested),
                PointAllocationKind.Skill => progression.TryAllocateSkill(state, targetId, requested),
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

    /// <summary>Starts, skips or cancels timed training at a skill master; takes the world lock.</summary>
    public OpStatus TryTrainSkill(ulong connectionId, ulong npcNetworkId, ushort skillId, SkillTrainingOp operation)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (operation == SkillTrainingOp.Start || npcNetworkId != 0UL)
            {
                if (!people.TryGetPerson(npcNetworkId, NpcCapabilities.SkillMaster, out _))
                {
                    return OpStatus.Invalid;
                }

                if (!people.TryGetBody(npcNetworkId, out Entity master) || !people.IsBeside(state.Entity, master))
                {
                    return OpStatus.Forbidden;
                }
            }

            long utcNowMs = time.GetUtcNow().ToUnixTimeMilliseconds();
            OpStatus opStatus = operation switch
            {
                SkillTrainingOp.Start => progression.TryStartSkillTraining(state, skillId, utcNowMs),
                SkillTrainingOp.SkipWithDiamonds => progression.TrySkipSkillTraining(state, utcNowMs),
                SkillTrainingOp.Cancel => progression.TryCancelSkillTraining(state),
                _ => OpStatus.Invalid,
            };
            if (opStatus != OpStatus.Ok)
            {
                return opStatus;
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

            OpStatus equipStatus = progression.TryEquipSkill(state, slotIndex, skillId);
            if (equipStatus != OpStatus.Ok)
            {
                return equipStatus;
            }

            updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;
    }
}
