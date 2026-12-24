// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;
using Carbon.Progression.Rewards;

namespace Carbon.Application.Parties;

/// <content>Party pings (ADR-122 D4). A ping changes no world state, so it is relayed off the tick.</content>
public sealed partial class PartyService
{
    /// <summary>Gets or sets which world a connection is in; without it every member counts as in the sender's world.</summary>
    internal Func<ulong, string>? WorldOf { get; set; }

    /// <inheritdoc/>
    public void Ping(ulong connectionId, int tileX, int tileY, PartyPingKind kind)
    {
        if (kind is < PartyPingKind.Go or > PartyPingKind.Loot ||
            tileX is < -SocialLimits.MaxPartyPingTile or > SocialLimits.MaxPartyPingTile ||
            tileY is < -SocialLimits.MaxPartyPingTile or > SocialLimits.MaxPartyPingTile)
        {
            return;
        }

        Span<ulong> members = stackalloc ulong[PartyRewardSplit.MaxMembers];
        int count = 0;
        string name;
        lock (_gate)
        {
            if (!_online.TryGetValue(connectionId, out (Guid Id, string Name) me) || !_partyOf.TryGetValue(me.Id, out Party? party) ||
                !party.Seats[party.IndexOf(me.Id)].TryTakePing(_time.GetUtcNow()))
            {
                return;
            }

            name = me.Name;
            foreach (PartySeat seat in party.Seats)
            {
                if (seat.ConnectionId != 0UL)
                {
                    members[count++] = seat.ConnectionId;
                }
            }
        }

        // Outside the gate: the world lookup and the block list are the world's and the chat's.
        Func<ulong, string>? worldOf = this.WorldOf;
        string? world = worldOf?.Invoke(connectionId);
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            ulong member = members[i];
            if (string.Equals(worldOf?.Invoke(member), world, StringComparison.Ordinal) &&
                (member == connectionId || _blocks?.IsBlocking(member, name) != true))
            {
                members[kept++] = member;
            }
        }

        _sink.SendPartyPing(members[..kept], name, tileX, tileY, kind);
    }
}
