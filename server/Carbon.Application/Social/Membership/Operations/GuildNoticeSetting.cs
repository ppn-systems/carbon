// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership.Operations;

/// <summary>A member sets or clears the guild's notice.</summary>
internal sealed class GuildNoticeSetting(SocialState state, GuildActorGate actors, GuildNameRules names, GuildMessages messages)
{
    public async ValueTask SetAsync(ulong connectionId, string rawNotice)
    {
        string trimmed = rawNotice.Trim();
        string cleanNotice;
        if (trimmed.Length == 0)
        {
            cleanNotice = string.Empty;
        }
        else if (ChatTextSanitizer.TryClean(trimmed, SocialLimits.MaxGuildNoticeLength, out string cleaned))
        {
            cleanNotice = names.MaskText(cleaned);
        }
        else
        {
            await state.RefuseAsync(connectionId, SystemNoticeKind.GuildNoticeInvalid).ConfigureAwait(false);
            return;
        }

        Guild guild;
        string editorName;
        List<ulong> members = [];
        lock (state.Gate)
        {
            if (!actors.TryGetActorLocked(connectionId, static (_, _) => true, out GuildSeat actor))
            {
                return;
            }

            guild = actor.Guild;
            if (guild.SetNotice(actor.Member.CharacterId, cleanNotice) != GuildRefusal.None)
            {
                state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            editorName = actor.Member.Name;
            messages.CollectOnlineMembersLocked(guild, members);
            state.Saves.EnqueueGuild(guild.ToRecord());
        }

        state.NotifyAll(members, SystemNoticeKind.GuildNoticeUpdated, editorName);
        messages.SendGuildChangedEvent(guild);
        await state.DrainSavesAsync().ConfigureAwait(false);
    }
}
