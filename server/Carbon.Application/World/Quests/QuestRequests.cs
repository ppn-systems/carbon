// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Progression.Quests;
using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;

namespace Carbon.Application.World.Quests;

/// <summary>The four requests of a player about its quest (ADR-107, ADR-121): accept, turn in, skip, track. Queued for the tick, and run on it.</summary>
internal sealed class QuestRequests(
    Lock gate,
    PlayerRegistry players,
    BagLocks bags,
    QuestRules rules,
    QuestAcceptance acceptance,
    QuestHandIn handIn,
    QuestJournal journal,
    WorldCommandQueue commands) : IWorldQuestService, IWorldCommandHandler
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

    /// <summary>Turns the accepted quest in; a talk quest beside its NPC (<paramref name="npcNetworkId"/>).</summary>
    public OpStatus TryTurnIn(ulong connectionId, ulong npcNetworkId)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead || state.IsCreative ||
                bags.IsBagLocked(connectionId))
            {
                return OpStatus.Forbidden;
            }

            return handIn.TryHandInLocked(state, npcNetworkId);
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


    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds =>
        [WorldCommandKind.QuestAccept, WorldCommandKind.QuestTurnIn, WorldCommandKind.QuestTrack, WorldCommandKind.QuestSkip];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestAcceptAsync(ulong connectionId) =>
        commands.SubmitAsync(WorldCommandKind.QuestAccept, connectionId, arg0: 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestTurnInAsync(ulong connectionId, ulong npcNetworkId) =>
        commands.SubmitEntityCommandAsync(WorldCommandKind.QuestTurnIn, connectionId, npcNetworkId, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestTrackAsync(ulong connectionId, bool tracked) =>
        commands.SubmitAsync(WorldCommandKind.QuestTrack, connectionId, arg0: tracked ? (ushort)1 : (ushort)0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestSkipAsync(ulong connectionId) =>
        commands.SubmitAsync(WorldCommandKind.QuestSkip, connectionId, arg0: 0);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => new(
        command.Kind == WorldCommandKind.QuestAccept ? this.TryAccept(command.ConnectionId)
        : command.Kind == WorldCommandKind.QuestTurnIn ? this.TryTurnIn(command.ConnectionId, ((ulong)(uint)command.TileY << 32) | (uint)command.TileX)
        : command.Kind == WorldCommandKind.QuestTrack ? this.TryTrack(command.ConnectionId, command.Arg0 != 0)
        : this.TrySkip(command.ConnectionId),
        0);
}
