// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;

namespace Carbon.Application.Social.Membership;

/// <summary>Who hears the Guild chat channel.</summary>
internal sealed class GuildChatChannel(SocialState state, GuildSeats seats, GuildMessages messages) : IGuildChannel
{
    public bool TryCollectGuildRecipients(ulong connectionId, List<ulong> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        lock (state.Gate)
        {
            if (!seats.TryGetLocked(connectionId, out GuildSeat seat))
            {
                return false;
            }

            messages.CollectOnlineMembersLocked(seat.Guild, output);
            return true;
        }
    }
}
