// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Contracts.Common;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Quests;

/// <summary>What a player decides about their quest (ADR-107, ADR-121): accept, turn in, skip, track. Each takes the world lock.</summary>
internal sealed class QuestChoices(
    Lock gate,
    PlayerRegistry players,
    BagLocks bags,
    QuestRules rules,
    QuestAcceptance acceptance,
    QuestHandIn handIn,
    QuestJournal journal)
{
    /// <summary>Accepts the current quest; what the player already has counts at once.</summary>
    public OpStatus TryAccept(ulong connectionId)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead || state.IsCreative)
            {
                return OpStatus.Forbidden;
            }

            QuestVerdict verdict = QuestChainRules.MayAccept(rules.Catalog, state.Quest);
            if (verdict != QuestVerdict.Allowed)
            {
                return verdict == QuestVerdict.ChainOver ? OpStatus.NotFound : OpStatus.Conflict;
            }

            acceptance.AcceptLocked(state);
            return OpStatus.Ok;
        }
    }

    /// <summary>
    /// Turns the accepted quest in; a talk quest beside its NPC (<paramref name="npcNetworkId"/>), a quest with a choice with
    /// its <paramref name="answer"/>.
    /// </summary>
    public OpStatus TryTurnIn(ulong connectionId, ulong npcNetworkId, byte answer = 0)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead || state.IsCreative ||
                bags.IsBagLocked(connectionId))
            {
                return OpStatus.Forbidden;
            }

            return handIn.TryHandInLocked(state, npcNetworkId, answer);
        }
    }

    /// <summary>Passes over the current quest when it needs other players; nothing is paid (ADR-121 D3).</summary>
    public OpStatus TrySkip(ulong connectionId)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead || state.IsCreative)
            {
                return OpStatus.Forbidden;
            }

            QuestVerdict verdict = QuestChainRules.MaySkip(rules.Catalog, state.Quest);
            if (verdict != QuestVerdict.Allowed)
            {
                return verdict == QuestVerdict.ChainOver ? OpStatus.NotFound : OpStatus.Invalid;
            }

            journal.Write(state, state.Quest.PassOn(rules.Catalog));
            return OpStatus.Ok;
        }
    }

    /// <summary>Shows or hides the tracker line.</summary>
    public OpStatus TryTrack(ulong connectionId, bool tracked)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return OpStatus.Forbidden;
            }

            journal.Write(state, state.Quest.Track(tracked));
            return OpStatus.Ok;
        }
    }
}
