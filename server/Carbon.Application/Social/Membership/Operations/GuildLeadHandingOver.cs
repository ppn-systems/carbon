// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Application.Social.Applications;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership.Operations;

/// <summary>The leader makes another member the leader.</summary>
internal sealed class GuildLeadHandingOver(SocialState state, GuildMemberTargets targets, GuildMessages messages, ApplicationMessages applications)
{
    public async ValueTask HandOverAsync(ulong connectionId, string targetName)
    {
        if (!targets.TryCleanName(connectionId, targetName, out string name))
        {
            return;
        }

        Guild guild;
        string memberName;
        List<ulong> members = [];
        ApplicationSync? sync;
        lock (state.Gate)
        {
            if (!targets.TryFindLocked(connectionId, name, out GuildSeat actor, out GuildMember target))
            {
                return;
            }

            guild = actor.Guild;
            memberName = target.Name;
            messages.CollectOnlineMembersLocked(guild, members);
            if (!targets.Allowed(connectionId, guild.HandOverLead(actor.Member.CharacterId, target.CharacterId)))
            {
                return;
            }

            state.Saves.EnqueueGuild(guild.ToRecord());
            sync = applications.SyncForLocked(guild, target.CharacterId);
        }

        state.NotifyAll(members, SystemNoticeKind.GuildLeaderChanged, memberName);
        messages.SendGuildChangedEvent(guild);
        applications.Send(sync);
        await state.DrainSavesAsync().ConfigureAwait(false);
    }
}
