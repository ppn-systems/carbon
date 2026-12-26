// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Progression.Actors;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using System;
using System.Collections.Generic;
using System.Numerics;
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
    Dictionary<ulong, NpcActorProfile> actors,
    NpcCatalog npcs)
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
                if (!actors.TryGetValue(npcNetworkId, out NpcActorProfile npcMeta) ||
                    npcMeta.Kind != EntityKind.Npc ||
                    (npcs.GetSpec(npcMeta.ArchetypeId).Capabilities & NpcCapabilities.SkillMaster) == 0)
                {
                    return OpStatus.Invalid;
                }

                if (!simulation.TryGetEntityByNetworkId(npcNetworkId, out Entity npcEntity) ||
                    !simulation.Entities.HasTransform(state.Entity) ||
                    !simulation.Entities.HasTransform(npcEntity) ||
                    Vector2.DistanceSquared(
                        simulation.Entities.GetTransform(state.Entity).Position,
                        simulation.Entities.GetTransform(npcEntity).Position) > EconomyService.VendorRangeSq)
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
