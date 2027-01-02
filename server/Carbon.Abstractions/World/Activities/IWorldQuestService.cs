// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Activities;

/// <summary>The quest requests of one world (ADR-107, ADR-121).</summary>
public interface IWorldQuestService
{
    /// <summary>Queues accepting the current quest for the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitQuestAcceptAsync(ulong connectionId);

    /// <summary>
    /// Queues turning the accepted quest in for the next tick; a talk quest beside its NPC. <paramref name="answer"/> is the
    /// option of a quest that asks for a choice, 0 for any other (ADR-223 D14).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitQuestTurnInAsync(ulong connectionId, ulong npcNetworkId, byte answer = 0);

    /// <summary>Queues showing or hiding the tracker line for the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitQuestTrackAsync(ulong connectionId, bool tracked);

    /// <summary>Queues passing over a quest that needs other players for the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitQuestSkipAsync(ulong connectionId);
}
