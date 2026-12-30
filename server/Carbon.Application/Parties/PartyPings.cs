// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.Parties.State;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Parties;
using Carbon.Progression.Rewards;

namespace Carbon.Application.Parties;

/// <summary>
/// The pings of a party (ADR-122 D4). The gate of the parties guards the seats; it is never held while a world or a block
/// list is asked.
/// </summary>
public sealed class PartyPings : IPartyPingService
{
    private readonly System.Threading.Lock _gate;
    private readonly PartyOnline _online;
    private readonly PartyBook _book;
    private readonly IPartyOutboundSink _sink;
    private readonly IChatBlockList? _blocks;
    private readonly Func<ulong, string> _worldOf;
    private readonly TimeProvider _time;

    internal PartyPings(
        System.Threading.Lock gate,
        PartyOnline online,
        PartyBook book,
        IPartyOutboundSink sink,
        IChatBlockList? blocks,
        Func<ulong, string> worldOf,
        TimeProvider time)
    {
        _gate = gate;
        _online = online;
        _book = book;
        _sink = sink;
        _blocks = blocks;
        _worldOf = worldOf;
        _time = time;
    }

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
            if (!_online.TryGet(connectionId, out (Guid Id, string Name) me) || !_book.TryGet(me.Id, out Party? party) ||
                !party.SeatOf(me.Id).TryTakePing(_time.GetUtcNow()))
            {
                return;
            }

            name = me.Name;
            // By index: enumerating the list through its interface would box on every call.
            for (int i = 0; i < party.Seats.Count; i++)
            {
                PartySeat seat = party.Seats[i];
                if (seat.IsOnline)
                {
                    members[count++] = seat.ConnectionId;
                }
            }
        }

        // Outside the gate: the world lookup and the block list are the world's and the chat's.
        string world = _worldOf(connectionId);
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            ulong member = members[i];
            if (string.Equals(_worldOf(member), world, StringComparison.Ordinal) &&
                (member == connectionId || _blocks?.IsBlocking(member, name) != true))
            {
                members[kept++] = member;
            }
        }

        _sink.SendPartyPingedEvent(members[..kept], name, tileX, tileY, kind);
    }
}
