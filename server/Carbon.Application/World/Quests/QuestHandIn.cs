// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Progression.Quests;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Quests;

/// <summary>Turns the accepted quest in: a talk quest beside its NPC, any other when its goal is met. Call under the world lock.</summary>
internal sealed class QuestHandIn(
    QuestRules rules,
    QuestReward reward,
    QuestJournal journal,
    ICharacterChanges characters,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    WorldSimulation simulation)
{
    /// <summary>
    /// Pays the reward and opens the next quest, all or nothing: with no room for the items or the gold nothing changes.
    /// </summary>
    public OpStatus TryHandInLocked(PlayerState state, ulong npcNetworkId)
    {
        int index = state.Quest.Completed;
        bool besideNpc = !QuestChainRules.IsOver(rules.Catalog, index) &&
            this.IsBesideNpc(state, npcNetworkId, (ushort)rules.TargetOf(index));
        QuestVerdict verdict = QuestChainRules.MayTurnIn(rules.Catalog, state.Quest, besideNpc);
        if (verdict != QuestVerdict.Allowed)
        {
            return verdict switch
            {
                QuestVerdict.NotAccepted => OpStatus.NotFound,
                QuestVerdict.NotBesideNpc => OpStatus.OutOfRange,
                QuestVerdict.Allowed or QuestVerdict.ChainOver or QuestVerdict.AlreadyAccepted or QuestVerdict.NotSkippable or
                QuestVerdict.GoalNotMet or _ => OpStatus.Conflict,
            };
        }

        OpStatus refusal = reward.RefusalLocked(state, index);
        if (refusal != OpStatus.Ok)
        {
            return refusal;
        }

        // From here nothing can fail: the quest is closed first, so no hook below can see it open again.
        state.Quest = state.Quest.PassOn(rules.Catalog);
        reward.PayLocked(state, index);
        journal.TellCompleted(state, index);
        journal.Tell(state);
        characters.MarkDirty(state, inventoryChanged: true);
        return OpStatus.Ok;
    }

    private bool IsBesideNpc(PlayerState state, ulong npcNetworkId, ushort archetypeId) =>
        actorsByNetworkId.TryGetValue(npcNetworkId, out NpcActorProfile npc) &&
        npc.Kind == EntityKind.Npc && npc.ArchetypeId == archetypeId &&
        simulation.TryGetEntityByNetworkId(npcNetworkId, out Carbon.Simulation.ECS.Entity entity) &&
        simulation.Entities.HasTransform(entity) && simulation.Entities.HasTransform(state.Entity) &&
        Vector2.DistanceSquared(
            simulation.Entities.GetTransform(state.Entity).Position,
            simulation.Entities.GetTransform(entity).Position) <= EconomyService.VendorRangeSq;
}
