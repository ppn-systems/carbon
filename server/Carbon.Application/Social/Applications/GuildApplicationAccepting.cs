// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.Membership;
using Carbon.Application.Social.Membership.Operations;
using Carbon.Application.Social.State;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Applications;

/// <summary>An officer accepts an application, and the applicant joins.</summary>
internal sealed class GuildApplicationAccepting(
    SocialState state,
    GuildActorGate actors,
    GuildApplicationBook applications,
    GuildApplicants applicants,
    GuildJoining joining,
    GuildMessages guildMessages,
    ApplicationMessages messages)
{
    public async ValueTask AcceptAsync(ulong connectionId, string targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            await state.RefuseAsync(connectionId, SystemNoticeKind.GuildApplicationNotFound).ConfigureAwait(false);
            return;
        }

        // Read before the lock, which no store call runs under.
        Guid? applicantId = applicants.FindId(connectionId, name);
        long seen = applicantId is Guid id ? await applicants.ReadLastSeenAsync(id).ConfigureAwait(false) : 0L;

        Guild guild;
        ulong applicantConnection = 0UL;
        GuildJoined? joined = null;
        List<ulong> officers = [];
        GuildApplicationsView officerView;
        List<(ulong[] Officers, GuildApplicationsView View)> otherGuilds = [];
        lock (state.Gate)
        {
            if (!actors.TryGetActorLocked(connectionId, static (rank, _) => GuildPermissions.CanManageApplications(rank), out GuildSeat actor))
            {
                return;
            }

            guild = actor.Guild;
            GuildApplicationRecord? application = applications.Find(guild.Id, name);
            if (application is null)
            {
                state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationNotFound);
                return;
            }

            if (joining.IsBoundLocked(application.CharacterId))
            {
                _ = applications.Withdraw(guild.Id, application.CharacterId);
                state.Notices.Notify(connectionId, SystemNoticeKind.AlreadyInGuild, application.CharacterName);
            }
            else
            {
                ShownCharacter joiner = applicants.ShownLocked(application, applicantId, seen);
                joined = joining.TryJoinLocked(guild, application.CharacterId, joiner);
                if (joined is null)
                {
                    state.Notices.Notify(connectionId, SystemNoticeKind.GuildFull);
                    return;
                }

                applicantConnection = joiner.ConnectionId;
            }

            messages.CollectOnlineOfficersLocked(guild, officers);
            officerView = messages.BuildViewLocked(guild);
            if (joined is not null)
            {
                // The officers of this guild get its list above; only the other guilds are collected here.
                _ = joined.TouchedGuilds.Remove(guild.Id);
                messages.CollectUpdatesLocked(joined.TouchedGuilds, otherGuilds);
            }
        }

        if (joined is not null)
        {
            state.NotifyAll(joined.Members, SystemNoticeKind.GuildJoined, joined.Name);
            if (applicantConnection != 0UL)
            {
                state.Notices.Notify(applicantConnection, SystemNoticeKind.GuildApplicationAccepted, guild.Name);
            }

            guildMessages.SendGuildChangedEvent(guild);
            guildMessages.SendTag(joined.Everyone, joined.Name, guild.Tag);
        }

        messages.SendToOfficers(officers, officerView);
        messages.SendUpdates(otherGuilds);

        await state.DrainSavesAsync().ConfigureAwait(false);
    }
}
