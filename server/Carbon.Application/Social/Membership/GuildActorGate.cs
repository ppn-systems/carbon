// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Social.Membership;

/// <summary>
/// Lets a command through for a sender who is in a guild and may do it, and tells the others why not. Needs the social
/// gate.
/// </summary>
internal sealed class GuildActorGate(SocialState state, GuildSeats seats)
{
    public bool TryGetActorLocked(ulong connectionId, Func<GuildRank, int, bool> may, out GuildSeat actor)
    {
        actor = default;
        if (!state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
        {
            return false;
        }

        if (!seats.TryGetLocked(me, out GuildSeat seat))
        {
            state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
            return false;
        }

        if (!may(seat.Record.Rank, seat.Guild.Members.Count))
        {
            state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
            return false;
        }

        actor = seat;
        return true;
    }
}
