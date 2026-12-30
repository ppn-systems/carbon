// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.Applications;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership.Operations;

/// <summary>The invited player accepts or declines.</summary>
internal sealed class GuildInviteAnswering(
    SocialState state,
    GuildRegistry registry,
    GuildJoining joining,
    GuildMessages messages,
    ApplicationMessages applications)
{
    public async Task AnswerAsync(Guid guildId, Guid inviterId, Guid targetId, bool accept)
    {
        Guild guild;
        GuildJoined? joined;
        List<(ulong[] Officers, GuildApplicationsView View)> applicationUpdates = [];
        lock (state.Gate)
        {
            if (!state.ById.TryGetValue(targetId, out SocialMember? target))
            {
                return;
            }

            _ = state.ById.TryGetValue(inviterId, out SocialMember? inviter);
            if (!accept)
            {
                if (inviter is not null)
                {
                    state.Notices.Notify(inviter.ConnectionId, SystemNoticeKind.RequestDeclined, target.Name);
                }

                return;
            }

            // The invite stands only while the guild exists and the inviter may still invite into it.
            if (!registry.TryGetLocked(guildId, out Guild found) || !GuildPermissions.CanInvite(found.RankOf(inviterId)))
            {
                state.Notices.Notify(target.ConnectionId, SystemNoticeKind.OfferExpired);
                return;
            }

            guild = found;
            if (joining.IsBoundLocked(targetId))
            {
                state.Notices.Notify(target.ConnectionId, SystemNoticeKind.AlreadyInGuild, target.Name);
                return;
            }

            joined = joining.TryJoinLocked(
                guild, targetId, new ShownCharacter(target.ConnectionId, target.Name, target.Power, target.ClassId, 0L));
            if (joined is null)
            {
                state.Notices.Notify(target.ConnectionId, SystemNoticeKind.GuildFull);
                return;
            }

            applications.CollectUpdatesLocked(joined.TouchedGuilds, applicationUpdates);
        }

        state.NotifyAll(joined.Members, SystemNoticeKind.GuildJoined, joined.Name);
        messages.SendGuildChangedEvent(guild);
        messages.SendTag(joined.Everyone, joined.Name, guild.Tag);
        applications.SendUpdates(applicationUpdates);
        await state.DrainSavesAsync().ConfigureAwait(false);
    }
}
