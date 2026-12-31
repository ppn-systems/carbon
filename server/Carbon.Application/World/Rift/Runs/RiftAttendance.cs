// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.Parties.State;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Rift.Offers;
using Carbon.Items.Rift;
using Carbon.Progression.Rewards;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>
/// Who of a party, or who alone, stands in Skyhaven, on which connection, and whether they can be taken now. Without a
/// roster nobody is in a party. <see cref="ConnectionOf"/> takes the roster's lock only; what reads a player takes
/// Skyhaven's lock too, so it is not called under the lock of the offers.
/// </summary>
internal sealed class RiftAttendance(IWorldJourneys journeys, RiftKeeperDesk desk, string hubWorldId, Late<PartyRoster> parties)
{
    public bool HasParties => parties.OrNull is not null;

    public bool PartyExists(long partyId) => parties.OrNull is { } roster && roster.Exists(partyId);

    /// <summary>Gets the party the character is in, or <see langword="null"/>.</summary>
    public long? PartyOf(Guid characterId) =>
        parties.OrNull is { } roster && roster.TryGetPartyId(characterId, out long partyId) ? partyId : null;

    /// <summary>Gets whether the character leads their party.</summary>
    public bool Leads(Guid characterId) =>
        parties.OrNull is { } roster && roster.TryGetLeader(characterId, out Guid leader) && leader == characterId;

    /// <summary>Gets who asks on a connection in Skyhaven, and whether they may be moved now.</summary>
    public bool TryReadRequester(ulong connectionId, out Guid characterId, out bool ready)
    {
        (characterId, ready) = (Guid.Empty, false);
        return this.IsInSkyhaven(connectionId) && desk.TryReadRiftPlayer(connectionId, out characterId, out _, out ready);
    }

    /// <summary>Gets the connection the character is in Skyhaven on, or 0.</summary>
    public ulong ConnectionInSkyhaven(Guid characterId) =>
        desk.ConnectionOfRiftPlayer(characterId) is ulong connection && connection != 0UL && this.IsInSkyhaven(connection)
            ? connection
            : 0UL;

    /// <summary>Gets the connection the member of this party is in Skyhaven on, or 0.</summary>
    public ulong ConnectionOf(Guid characterId, long partyId)
    {
        if (this.PartyOf(characterId) != partyId)
        {
            return 0UL;
        }

        Span<PartyMemberRef> members = stackalloc PartyMemberRef[PartyRewardSplit.MaxMembers];
        int count = parties.OrNull!.CopyMembers(characterId, members);
        for (int i = 0; i < count; i++)
        {
            if (members[i].CharacterId == characterId)
            {
                return members[i].ConnectionId != 0UL && this.IsInSkyhaven(members[i].ConnectionId) ? members[i].ConnectionId : 0UL;
            }
        }

        return 0UL;
    }

    /// <summary>The character alone, asked on the connection they open on; empty when they are not there.</summary>
    public List<RiftCandidate> Alone(ulong connectionId, Guid characterId) =>
        this.TryMeet(connectionId, characterId, out string name, out _) ? [new RiftCandidate(characterId, name, connectionId)] : [];

    /// <summary>The members of the leader's party who are in Skyhaven now, in join order.</summary>
    public List<RiftCandidate> WhoCanBeAsked(Guid leaderId)
    {
        Span<PartyMemberRef> members = stackalloc PartyMemberRef[PartyRewardSplit.MaxMembers];
        int count = parties.OrNull?.CopyMembers(leaderId, members) ?? 0;
        List<RiftCandidate> asked = new(count);
        for (int i = 0; i < count; i++)
        {
            if (members[i].ConnectionId != 0UL &&
                this.TryMeet(members[i].ConnectionId, members[i].CharacterId, out string name, out _))
            {
                asked.Add(new RiftCandidate(members[i].CharacterId, name, members[i].ConnectionId));
            }
        }

        return asked;
    }

    /// <summary>Whether the one asked stands on the connection they agreed on and may be moved.</summary>
    public bool CanBeTaken(Guid characterId, RiftGroup group, ulong agreedOn) =>
        agreedOn != 0UL && (!group.TryGetParty(out long partyId) || this.ConnectionOf(characterId, partyId) == agreedOn) &&
        this.TryMeet(agreedOn, characterId, out _, out bool ready) && ready;

    private bool TryMeet(ulong connectionId, Guid characterId, out string name, out bool ready)
    {
        (name, ready) = (string.Empty, false);
        return this.IsInSkyhaven(connectionId) &&
            desk.TryReadRiftPlayer(connectionId, out Guid id, out name, out ready) && id == characterId;
    }

    private bool IsInSkyhaven(ulong connectionId) =>
        string.Equals(journeys.WorldIdOf(connectionId), hubWorldId, StringComparison.OrdinalIgnoreCase);
}
