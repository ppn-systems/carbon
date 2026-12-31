// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Application.Social.Applications;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership.Operations;

/// <summary>A member puts another out of the guild.</summary>
internal sealed class GuildExpelling(
    SocialState state,
    GuildMemberTargets targets,
    GuildRegistry registry,
    GuildMessages messages,
    ApplicationMessages applications)
{
    public async ValueTask KickAsync(ulong connectionId, string targetName)
    {
        if (!targets.TryCleanName(connectionId, targetName, out string name))
        {
            return;
        }

        Guild guild;
        string memberName;
        List<ulong> members = [];
        List<ulong> everyone = [];
        ulong kickedConnection = 0UL;
        lock (state.Gate)
        {
            if (!targets.TryFindLocked(connectionId, name, out GuildSeat actor, out GuildMember target))
            {
                return;
            }

            guild = actor.Guild;
            memberName = target.Name;
            messages.CollectOnlineMembersLocked(guild, members);
            if (!targets.Allowed(connectionId, guild.Kick(actor.Member.CharacterId, target.CharacterId)))
            {
                return;
            }

            registry.MemberLeftLocked(guild, target.CharacterId);
            if (state.ById.TryGetValue(target.CharacterId, out SocialMember? kicked))
            {
                kickedConnection = kicked.ConnectionId;
            }

            everyone.AddRange(state.ByConnection.Keys);
        }

        state.NotifyAll(members, SystemNoticeKind.GuildKicked, memberName);
        messages.SendGuildChangedEvent(guild);
        if (kickedConnection != 0UL)
        {
            messages.SendEmptyInfo(kickedConnection);
            applications.SendNone(kickedConnection);
        }

        messages.SendTag(everyone, memberName, string.Empty);
        await state.DrainSavesAsync().ConfigureAwait(false);
    }
}
