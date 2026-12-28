// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Progression.Actors;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Progression;

/// <summary>Timed training asked of a skill master: who may ask, and whether the master is beside them.</summary>
internal sealed class SkillMasterLessons(
    Lock gate,
    PlayerRegistry players,
    WorldSimulation simulation,
    SkillTrainingService training,
    PlayerUpdateReplicator updates,
    TimeProvider time,
    NpcReach people)
{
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
                SkillTrainingOp.Start => training.TryStartSkillTraining(state, skillId, utcNowMs),
                SkillTrainingOp.SkipWithDiamonds => training.TrySkipSkillTraining(state, utcNowMs),
                SkillTrainingOp.Cancel => training.TryCancelSkillTraining(state),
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
}
