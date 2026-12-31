// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Application.Social.Applications;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership.Operations;

/// <summary>A member leaves; the last one takes the guild with them.</summary>
internal sealed class GuildLeaving(
    SocialState state,
    GuildRegistry registry,
    GuildActorGate actors,
    GuildMessages messages,
    ApplicationMessages applications)
{
    public async ValueTask LeaveAsync(ulong connectionId)
    {
        Guild guild;
        string myName;
        List<ulong> members = [];
        List<ulong> everyone = [];
        bool disband;
        lock (state.Gate)
        {
            // Whether this member may leave is the guild's to answer.
            if (!actors.TryGetActorLocked(connectionId, static (_, _) => true, out GuildSeat actor))
            {
                return;
            }

            guild = actor.Guild;
            myName = actor.Member.Name;
            messages.CollectOnlineMembersLocked(guild, members);
            GuildRefusal refusal = guild.Leave(actor.Member.CharacterId);
            disband = refusal == GuildRefusal.LastMember;
            if (disband)
            {
                registry.DisbandLocked(guild);
            }
            else if (refusal == GuildRefusal.None)
            {
                registry.MemberLeftLocked(guild, actor.Member.CharacterId);
            }
            else
            {
                state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            everyone.AddRange(state.ByConnection.Keys);
        }

        if (disband)
        {
            state.NotifyAll(members, SystemNoticeKind.GuildDisbanded, guild.Name);
        }
        else
        {
            state.NotifyAll(members, SystemNoticeKind.GuildLeft, myName);
            messages.SendGuildChangedEvent(guild);
        }

        applications.SendNone(connectionId);
        messages.SendEmptyInfo(connectionId);
        messages.SendTag(everyone, myName, string.Empty);
        await state.DrainSavesAsync().ConfigureAwait(false);
    }
}
