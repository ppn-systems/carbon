// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Common;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Quests;

/// <summary>Turns the accepted quest in: a talk quest beside its NPC, any other when its goal is met. Call under the world lock.</summary>
internal sealed class QuestHandIn(
    QuestRules rules,
    QuestReward reward,
    QuestJournal journal,
    ICharacterChanges characters,
    NpcReach people)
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
        people.TryGetPerson(npcNetworkId, out NpcActorProfile npc) && npc.ArchetypeId == archetypeId &&
        people.TryGetBody(npcNetworkId, out Carbon.Simulation.ECS.Entity body) && people.IsBeside(state.Entity, body);
}
