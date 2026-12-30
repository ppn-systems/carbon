// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World.Players;

/// <summary>What a player asks about their own body: resting and coming back from death.</summary>
public interface IWorldSurvivalService
{
    /// <summary>
    /// Queues a request to start resting (sleeping in a bed within reach, otherwise sitting) or to stand the player
    /// up (ADR-018). It runs on the next fixed tick (ADR-017).
    /// </summary>
    /// <param name="connectionId">Requesting connection.</param>
    /// <param name="rest"><see langword="true"/> to rest, <see langword="false"/> to stand up.</param>
    /// <returns>The outcome: <see cref="OpStatus.Ok"/>, or <see cref="OpStatus.Forbidden"/> when not in the world or dead.</returns>
    ValueTask<WorldMutationOutcome> SubmitSetRestingAsync(ulong connectionId, bool rest);

    /// <summary>
    /// Queues a dead player's respawn request (ADR-031) at either the sanctuary or in-place with a diamond.
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitRespawnAsync(ulong connectionId, Carbon.Contracts.Entities.Death.RespawnMode mode = Contracts.Entities.Death.RespawnMode.Sanctuary);
}
