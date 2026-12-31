// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.Directory;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Applications;

/// <summary>A player takes their application back.</summary>
internal sealed class GuildApplicationCancelling(
    SocialState state,
    GuildRegistry registry,
    GuildApplicationBook applications,
    ApplicationMessages messages,
    GuildDirectoryQueries directory)
{
    public async ValueTask CancelAsync(ulong connectionId, string guildTag)
    {
        string tag = guildTag.Trim().ToUpperInvariant();
        if (tag.Length == 0)
        {
            await state.RefuseAsync(connectionId, SystemNoticeKind.GuildApplicationNotFound).ConfigureAwait(false);
            return;
        }

        string guildName;
        List<ulong> officers = [];
        GuildApplicationsView officerView;
        GuildDirectoryView refreshedDirectory;
        lock (state.Gate)
        {
            if (!state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!registry.TryGetByTagLocked(tag, out Guild guild) || !applications.Withdraw(guild.Id, me.CharacterId))
            {
                state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationNotFound);
                return;
            }

            guildName = guild.Name;
            messages.CollectOnlineOfficersLocked(guild, officers);
            officerView = messages.BuildViewLocked(guild);
            refreshedDirectory = directory.BuildDirectoryViewLocked(me, me.LastDirectoryQuery, me.LastDirectorySort, me.LastDirectoryPage);
        }

        state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationCancelled, guildName);
        messages.SendDirectory(connectionId, refreshedDirectory);
        messages.SendToOfficers(officers, officerView);

        await state.DrainSavesAsync().ConfigureAwait(false);
    }
}
