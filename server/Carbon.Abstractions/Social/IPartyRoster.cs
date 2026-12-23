// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Social;

/// <summary>
/// Who is in whose party (ADR-101), across every world. Safe to call from the world tick: it never takes a world lock
/// and allocates nothing.
/// </summary>
public interface IPartyRoster
{
    /// <summary>
    /// Copies the members of <paramref name="characterId"/>'s party, itself included, in join order.
    /// </summary>
    /// <param name="characterId">Any member.</param>
    /// <param name="members">At least five long.</param>
    /// <returns>The number of members, or 0 when the character is in no party.</returns>
    int CopyMembers(Guid characterId, Span<PartyMemberRef> members);

    /// <summary>The leader of <paramref name="characterId"/>'s party.</summary>
    bool TryGetLeader(Guid characterId, out Guid leaderId);

    /// <summary>The number of the party <paramref name="characterId"/> is in; numbers are never used twice.</summary>
    bool TryGetPartyId(Guid characterId, out long partyId);

    /// <summary>Whether the party still exists.</summary>
    bool Exists(long partyId);

    /// <summary>
    /// Whether the party ended only because the held seat of a disconnected member ran out (not by a disband, kick or
    /// leave), and whose seat that was.
    /// </summary>
    bool TryGetLapse(long partyId, out Guid characterId);

    /// <summary>A counter that grows by one per call for that party: the round-robin turn of item drops.</summary>
    int TakeLootTurn(Guid characterId);
}
