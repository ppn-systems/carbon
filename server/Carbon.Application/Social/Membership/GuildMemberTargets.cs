// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership;

/// <summary>Finds the member a command of another member is about.</summary>
internal sealed class GuildMemberTargets(SocialState state, GuildActorGate actors)
{
    /// <summary>Cleans the name a command carries; the sender is told when nobody can be called that.</summary>
    public bool TryCleanName(ulong connectionId, string targetName, out string name)
    {
        if (ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out name))
        {
            return true;
        }

        state.Notices.Notify(connectionId, SystemNoticeKind.PlayerNotFound, SocialState.ShortName(targetName));
        return false;
    }

    /// <summary>Gets the sender's seat and the member of that name in the same guild; the sender is told when there is none.</summary>
    public bool TryFindLocked(ulong connectionId, string name, out GuildSeat actor, out GuildMember target)
    {
        target = null!;
        if (!actors.TryGetActorLocked(connectionId, static (_, _) => true, out actor))
        {
            return false;
        }

        if (actor.Guild.TryGetMember(name, out GuildMember found))
        {
            target = found;
            return true;
        }

        state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
        return false;
    }

    /// <summary>Gets whether the guild allowed the change; the sender is told when it did not.</summary>
    public bool Allowed(ulong connectionId, GuildRefusal refusal)
    {
        if (refusal == GuildRefusal.None)
        {
            return true;
        }

        state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
        return false;
    }
}
