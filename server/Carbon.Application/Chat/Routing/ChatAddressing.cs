// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.Chat.Notices;
using Carbon.Application.Social.State;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Chat.Routing;

/// <summary>Finds whom a line's channel is for; a sender whose channel has nobody to reach is told why.</summary>
internal sealed class ChatAddressing(ChatRoster roster, SystemNotices notices, IGuildChannel? guild, IPartyChannel? party)
{
    /// <param name="sender">Who sends the line.</param>
    /// <param name="channel">The channel of the line.</param>
    /// <param name="targetName">Whom a whisper names.</param>
    /// <param name="group">The recipients of a Guild or Party line, else <see langword="null"/>.</param>
    /// <param name="target">Whom a whisper reaches, else <see langword="null"/>.</param>
    public bool TryAddress(ChatMember sender, ChatChannel channel, string? targetName, out List<ulong>? group, out ChatMember? target)
    {
        group = null;
        target = null;
        if (channel == ChatChannel.Guild)
        {
            // ADR-060: the Guild channel reaches the sender's online guild members; a player in no guild is told so.
            group = new List<ulong>(16);
            if (guild?.TryCollectGuildRecipients(sender.ConnectionId, group) != true)
            {
                notices.Tell(sender, SystemNoticeKind.GuildUnavailable);
                return false;
            }
        }

        if (channel == ChatChannel.Party)
        {
            group = new List<ulong>(8);
            if (party?.TryCollectPartyRecipients(sender.ConnectionId, group) != true)
            {
                notices.Tell(sender, SystemNoticeKind.PartyRefused, string.Empty);
                return false;
            }
        }

        if (channel == ChatChannel.Whisper)
        {
            if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name) ||
                !roster.TryGetByName(name, out target))
            {
                notices.Tell(sender, SystemNoticeKind.PlayerNotFound, SocialState.ShortName(targetName));
                return false;
            }

            if (target == sender)
            {
                notices.Tell(sender, SystemNoticeKind.MessageRejected);
                return false;
            }
        }

        return true;
    }
}
