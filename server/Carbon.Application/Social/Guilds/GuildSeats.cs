// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Social.State;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Guilds;

/// <summary>
/// The one answer to "who is this, and in which guild": the use cases, the vault and the war roster ask here.
/// The <c>Locked</c> methods need the social gate.
/// </summary>
internal sealed class GuildSeats(SocialState state, GuildRegistry registry)
{
    public bool TryGetLocked(SocialMember member, out GuildSeat seat)
    {
        if (registry.TryGetGuildOfLocked(member.CharacterId, out Guild guild) && guild.TryGetMember(member.CharacterId, out GuildMember record))
        {
            seat = new GuildSeat(member, guild, record);
            return true;
        }

        seat = default;
        return false;
    }

    public bool TryGetLocked(ulong connectionId, out GuildSeat seat)
    {
        if (state.ByConnection.TryGetValue(connectionId, out SocialMember? member))
        {
            return this.TryGetLocked(member, out seat);
        }

        seat = default;
        return false;
    }

    public bool TryGet(ulong connectionId, out GuildSeat seat)
    {
        lock (state.Gate)
        {
            return this.TryGetLocked(connectionId, out seat);
        }
    }
}
