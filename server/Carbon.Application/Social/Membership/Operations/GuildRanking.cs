// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Carbon.Application.Social.Applications;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership.Operations;

/// <summary>A member promotes or demotes another.</summary>
internal sealed class GuildRanking(SocialState state, GuildMemberTargets targets, GuildMessages messages, ApplicationMessages applications)
{
    public async ValueTask ChangeAsync(ulong connectionId, string targetName, bool promote)
    {
        if (!targets.TryCleanName(connectionId, targetName, out string name))
        {
            return;
        }

        Guild guild;
        string memberName;
        GuildRank rank;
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
            GuildRefusal refusal = promote
                ? guild.Promote(actor.Member.CharacterId, target.CharacterId)
                : guild.Demote(actor.Member.CharacterId, target.CharacterId);
            if (!targets.Allowed(connectionId, refusal))
            {
                return;
            }

            rank = guild.RankOf(target.CharacterId);
            state.Saves.EnqueueGuild(guild.ToRecord());
            sync = applications.SyncForLocked(guild, target.CharacterId);
        }

        state.NotifyAll(members, SystemNoticeKind.GuildRankChanged, memberName, ((byte)rank).ToString(CultureInfo.InvariantCulture));
        messages.SendGuildChangedEvent(guild);
        applications.Send(sync);
        await state.DrainSavesAsync().ConfigureAwait(false);
    }
}
