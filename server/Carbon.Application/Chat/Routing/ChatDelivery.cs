// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.Chat.Moderation;
using Carbon.Contracts.Social.Chat;

namespace Carbon.Application.Chat.Routing;

/// <summary>Sends a line that may go out to those of its channel, and keeps it as evidence just before.</summary>
internal sealed class ChatDelivery(ChatAudience audience, INearbyPlayerQuery nearby, ChatEvidenceLog? evidence, float nearbyRadius)
{
    private readonly INearbyPlayerQuery _nearby = nearby ?? throw new ArgumentNullException(nameof(nearby));

    /// <param name="sender">Who sends the line.</param>
    /// <param name="channel">The channel of the line.</param>
    /// <param name="clean">The line as typed and cleaned, which evidence keeps.</param>
    /// <param name="line">The line as the others read it.</param>
    /// <param name="group">The recipients of a Guild or Party line.</param>
    /// <param name="target">Whom a whisper reaches.</param>
    public async ValueTask DeliverAsync(
        ChatMember sender, ChatChannel channel, string clean, string line, List<ulong>? group, ChatMember? target)
    {
        if (channel == ChatChannel.World)
        {
            evidence?.LineSent(sender.ConnectionId, channel, clean, Guid.Empty);
            audience.SendToAll(sender, line);
        }
        else if (channel == ChatChannel.Whisper)
        {
            bool delivered = !target!.IsBlocking(sender.Name);
            evidence?.LineSent(sender.ConnectionId, channel, clean, delivered ? target.CharacterId : Guid.Empty);
            audience.SendWhisper(sender, target, delivered, line);
        }
        else if (channel is ChatChannel.Guild or ChatChannel.Party)
        {
            evidence?.LineSent(sender.ConnectionId, channel, clean, Guid.Empty);
            audience.SendToListed(channel, sender, group!, line);
        }
        else
        {
            List<ulong> around = new(16);
            if (!await _nearby.CollectNearbyPlayersAsync(sender.ConnectionId, nearbyRadius, around).ConfigureAwait(false))
            {
                return;
            }

            evidence?.LineSent(sender.ConnectionId, channel, clean, Guid.Empty);
            audience.SendToListed(channel, sender, around, line);
        }
    }
}
