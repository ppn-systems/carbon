// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.Membership;
using Carbon.Application.Social.State;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Applications;

/// <summary>An officer declines an application.</summary>
internal sealed class GuildApplicationDeclining(
    SocialState state,
    GuildActorGate actors,
    GuildApplicationBook applications,
    ApplicationMessages messages)
{
    public async ValueTask DeclineAsync(ulong connectionId, string targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            await state.RefuseAsync(connectionId, SystemNoticeKind.GuildApplicationNotFound).ConfigureAwait(false);
            return;
        }

        string guildName;
        ulong applicantConnection = 0UL;
        List<ulong> officers = [];
        GuildApplicationsView officerView;
        lock (state.Gate)
        {
            if (!actors.TryGetActorLocked(connectionId, static (rank, _) => GuildPermissions.CanManageApplications(rank), out GuildSeat actor))
            {
                return;
            }

            Guild guild = actor.Guild;
            GuildApplicationRecord? application = applications.Find(guild.Id, name);
            if (application is null)
            {
                state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationNotFound);
                return;
            }

            _ = applications.Withdraw(guild.Id, application.CharacterId);

            guildName = guild.Name;
            if (state.ById.TryGetValue(application.CharacterId, out SocialMember? declined))
            {
                applicantConnection = declined.ConnectionId;
            }

            messages.CollectOnlineOfficersLocked(guild, officers);
            officerView = messages.BuildViewLocked(guild);
        }

        if (applicantConnection != 0UL)
        {
            state.Notices.Notify(applicantConnection, SystemNoticeKind.GuildApplicationDeclined, guildName);
        }

        messages.SendToOfficers(officers, officerView);

        await state.DrainSavesAsync().ConfigureAwait(false);
    }
}
