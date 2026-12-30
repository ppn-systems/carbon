// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Combat.Duels;
using Carbon.Contracts.Entities.Duels;

namespace Carbon.Abstractions.World.Activities;

/// <summary>Duel requests, applied on the next world tick (ADR-084).</summary>
public interface IWorldDuelService
{
    /// <summary>Invites, accepts, declines or forfeits.</summary>
    /// <param name="connectionId">Requesting connection.</param>
    /// <param name="action">What to do.</param>
    /// <param name="targetNetworkId">The other player (ignored by a forfeit).</param>
    /// <returns>The outcome; its revision holds the <see cref="DuelResult"/> of a refusal.</returns>
    ValueTask<WorldMutationOutcome> SubmitDuelCommandAsync(ulong connectionId, DuelAction action, ulong targetNetworkId);
}
