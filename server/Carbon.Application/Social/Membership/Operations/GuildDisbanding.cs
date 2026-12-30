// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Application.Social.Applications;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership.Operations;

/// <summary>The leader ends the guild.</summary>
internal sealed class GuildDisbanding(
    SocialState state,
    GuildRegistry registry,
    GuildActorGate actors,
    GuildMessages messages,
    ApplicationMessages applications)
{
    public async ValueTask DisbandAsync(ulong connectionId)
    {
        Guild guild;
        List<ulong> members = [];
        List<ulong> everyone = [];
        lock (state.Gate)
        {
            if (!actors.TryGetActorLocked(connectionId, static (rank, _) => GuildPermissions.CanDisband(rank), out GuildSeat actor))
            {
                return;
            }

            guild = actor.Guild;
            messages.CollectOnlineMembersLocked(guild, members);
            registry.DisbandLocked(guild);
            everyone.AddRange(state.ByConnection.Keys);
        }

        state.NotifyAll(members, SystemNoticeKind.GuildDisbanded, guild.Name);
        for (int i = 0; i < members.Count; i++)
        {
            messages.SendEmptyInfo(members[i]);
            applications.SendNone(members[i]);
        }

        GuildTagWire[] tags = new GuildTagWire[guild.Members.Count];
        for (int i = 0; i < tags.Length; i++)
        {
            tags[i] = new GuildTagWire { Name = guild.Members[i].Name, Tag = string.Empty };
        }

        messages.SendTags(everyone, tags);
        await state.DrainSavesAsync().ConfigureAwait(false);
    }
}
