// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Application.World.Commands;

namespace Carbon.Application.World.Quests;

/// <summary>The four requests of a player about its quest (ADR-107, ADR-121): queued for the tick, and run on it.</summary>
internal sealed class QuestRequests(QuestChoices choices, WorldCommandQueue commands) : IWorldQuestService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds =>
        [WorldCommandKind.QuestAccept, WorldCommandKind.QuestTurnIn, WorldCommandKind.QuestTrack, WorldCommandKind.QuestSkip];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestAcceptAsync(ulong connectionId) =>
        commands.SubmitAsync(WorldCommandKind.QuestAccept, connectionId, arg0: 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestTurnInAsync(ulong connectionId, ulong npcNetworkId, byte answer = 0) =>
        commands.SubmitEntityCommandAsync(WorldCommandKind.QuestTurnIn, connectionId, npcNetworkId, answer);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestTrackAsync(ulong connectionId, bool tracked) =>
        commands.SubmitAsync(WorldCommandKind.QuestTrack, connectionId, arg0: tracked ? (ushort)1 : (ushort)0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestSkipAsync(ulong connectionId) =>
        commands.SubmitAsync(WorldCommandKind.QuestSkip, connectionId, arg0: 0);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => new(
        command.Kind == WorldCommandKind.QuestAccept ? choices.TryAccept(command.ConnectionId)
        : command.Kind == WorldCommandKind.QuestTurnIn ? choices.TryTurnIn(command.ConnectionId, ((ulong)(uint)command.TileY << 32) | (uint)command.TileX, (byte)command.Arg0)
        : command.Kind == WorldCommandKind.QuestTrack ? choices.TryTrack(command.ConnectionId, command.Arg0 != 0)
        : choices.TrySkip(command.ConnectionId),
        0);
}
