// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership.Operations;

/// <summary>A member invites a player who is online.</summary>
internal sealed class GuildInviting(
    SocialState state,
    SocialRules rules,
    GuildActorGate actors,
    GuildJoining joining,
    SocialOffers offers,
    GuildInviteAnswering answering,
    TimeProvider time)
{
    public ValueTask InviteAsync(ulong connectionId, string targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            return state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, SocialState.ShortName(targetName));
        }

        SocialMember me;
        SocialMember target;
        Guild guild;
        lock (state.Gate)
        {
            if (!actors.TryGetActorLocked(connectionId, static (rank, _) => GuildPermissions.CanInvite(rank), out GuildSeat actor))
            {
                return ValueTask.CompletedTask;
            }

            me = actor.Member;
            guild = actor.Guild;
            if (!state.ByName.TryGetValue(name, out SocialMember? found))
            {
                return state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, name);
            }

            target = found;
            if (joining.IsBoundLocked(target.CharacterId))
            {
                return state.RefuseAsync(connectionId, SystemNoticeKind.AlreadyInGuild, target.Name);
            }

            if (guild.IsFull)
            {
                return state.RefuseAsync(connectionId, SystemNoticeKind.GuildFull);
            }

            if (!me.Requests.TryTake(time.GetUtcNow(), rules.MaxRequests, rules.RequestWindowSeconds))
            {
                return state.RefuseAsync(connectionId, SystemNoticeKind.TooManyRequests);
            }
        }

        Guid guildId = guild.Id;
        Guid inviterId = me.CharacterId;
        Guid targetId = target.CharacterId;
        offers.Offer(
            target.ConnectionId,
            me.Name,
            SystemNoticeKind.GuildInvite,
            TimeSpan.FromSeconds(rules.OfferLifetimeSeconds),
            accept => _ = answering.AnswerAsync(guildId, inviterId, targetId, accept),
            me.Name,
            guild.Name);
        state.Notices.Notify(connectionId, SystemNoticeKind.GuildInviteSent, target.Name);
        return ValueTask.CompletedTask;
    }
}
