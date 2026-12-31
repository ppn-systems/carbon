// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.Directory;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Applications;

/// <summary>A player applies to a guild.</summary>
internal sealed class GuildApplicationFiling(
    SocialState state,
    SocialRules rules,
    GuildRegistry registry,
    GuildApplicationBook applications,
    ApplicationMessages messages,
    GuildDirectoryQueries directory,
    TimeProvider time)
{
    public async ValueTask ApplyAsync(ulong connectionId, string guildTag)
    {
        string tag = guildTag.Trim().ToUpperInvariant();
        if (tag.Length == 0)
        {
            await state.RefuseAsync(connectionId, SystemNoticeKind.NotInGuild).ConfigureAwait(false);
            return;
        }

        string guildName;
        string applicantName;
        List<ulong> officers = [];
        GuildApplicationsView officerView;
        GuildDirectoryView refreshedDirectory;
        lock (state.Gate)
        {
            if (!state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (registry.IsBoundLocked(me.CharacterId))
            {
                state.Notices.Notify(connectionId, SystemNoticeKind.AlreadyInGuild, me.Name);
                return;
            }

            if (!registry.TryGetByTagLocked(tag, out Guild guild))
            {
                state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            if (guild.IsFull)
            {
                state.Notices.Notify(connectionId, SystemNoticeKind.GuildFull);
                return;
            }

            if (!this.MayFileLocked(me, guild))
            {
                return;
            }

            applications.File(new GuildApplicationRecord(guild.Id, me.CharacterId, me.Name, time.GetUtcNow(), me.Power, me.ClassId));

            guildName = guild.Name;
            applicantName = me.Name;
            messages.CollectOnlineOfficersLocked(guild, officers);
            officerView = messages.BuildViewLocked(guild);
            refreshedDirectory = directory.BuildDirectoryViewLocked(me, me.LastDirectoryQuery, me.LastDirectorySort, me.LastDirectoryPage);
        }

        state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationSent, guildName);
        messages.SendDirectory(connectionId, refreshedDirectory);
        state.NotifyAll(officers, SystemNoticeKind.GuildApplicationReceived, applicantName);
        messages.SendToOfficers(officers, officerView);

        await state.DrainSavesAsync().ConfigureAwait(false);
    }

    // The limits on applications, then the request budget; the sender is told which stops them.
    private bool MayFileLocked(SocialMember me, Guild guild)
    {
        IReadOnlySet<Guid>? mine = applications.GuildsAppliedTo(me.CharacterId);
        GuildApplicationRefusal refusal = GuildApplicationRules.Judge(
            mine?.Contains(guild.Id) == true, mine?.Count ?? 0, applications.Of(guild.Id).Count);
        if (refusal == GuildApplicationRefusal.AlreadyApplied)
        {
            state.Notices.Notify(me.ConnectionId, SystemNoticeKind.GuildApplicationExists, guild.Name);
            return false;
        }

        if (refusal != GuildApplicationRefusal.None)
        {
            int limit = refusal == GuildApplicationRefusal.PlayerLimit
                ? SocialLimits.MaxPendingApplicationsPerPlayer
                : SocialLimits.MaxGuildApplicationsPerGuild;
            state.Notices.Notify(me.ConnectionId, SystemNoticeKind.GuildApplicationLimitReached, limit.ToString(CultureInfo.InvariantCulture));
            return false;
        }

        if (!me.Requests.TryTake(time.GetUtcNow(), rules.MaxRequests, rules.RequestWindowSeconds))
        {
            state.Notices.Notify(me.ConnectionId, SystemNoticeKind.TooManyRequests);
            return false;
        }

        return true;
    }
}
