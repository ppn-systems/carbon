// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Abstractions.Chat;
using Carbon.Contracts.Social.Chat;

namespace Carbon.Application.Chat;

/// <summary>Sends a line to those who may hear it: the block list of each listener is applied here.</summary>
internal sealed class ChatAudience(ChatRoster roster, IChatOutboundSink sink)
{
    public void SendToAll(ChatMember sender, string line, ulong tick)
    {
        ulong[] recipients = ArrayPool<ulong>.Shared.Rent(Math.Max(1, roster.Count));
        try
        {
            int count = 0;
            foreach (KeyValuePair<ulong, ChatMember> kvp in roster.Members)
            {
                if (count == recipients.Length)
                {
                    break;
                }

                if (kvp.Value == sender || !kvp.Value.IsBlocking(sender.Name))
                {
                    recipients[count++] = kvp.Key;
                }
            }

            sink.SendChatMessageEvent(recipients.AsSpan(0, count), ChatChannel.World, sender.NetworkId, sender.Name, line, tick, isOutgoing: false);
        }
        finally
        {
            ArrayPool<ulong>.Shared.Return(recipients);
        }
    }

    /// <summary>
    /// Sends to the listed players, the sender added, those who block the sender taken out. The list is changed.
    /// </summary>
    public void SendToListed(ChatChannel channel, ChatMember sender, List<ulong> recipients, string line, ulong tick)
    {
        if (!recipients.Contains(sender.ConnectionId))
        {
            recipients.Add(sender.ConnectionId);
        }

        for (int i = recipients.Count - 1; i >= 0; i--)
        {
            if (recipients[i] != sender.ConnectionId &&
                (!roster.TryGet(recipients[i], out ChatMember? recipient) || recipient.IsBlocking(sender.Name)))
            {
                recipients.RemoveAt(i);
            }
        }

        sink.SendChatMessageEvent(CollectionsMarshal.AsSpan(recipients), channel, sender.NetworkId, sender.Name, line, tick, isOutgoing: false);
    }

    /// <summary>Sends a whisper to its target, when delivered, and its echo to the sender.</summary>
    public void SendWhisper(ChatMember sender, ChatMember target, bool delivered, string line, ulong tick)
    {
        if (delivered)
        {
            sink.SendChatMessageEvent([target.ConnectionId], ChatChannel.Whisper, sender.NetworkId, sender.Name, line, tick, isOutgoing: false);
        }

        sink.SendChatMessageEvent([sender.ConnectionId], ChatChannel.Whisper, target.NetworkId, target.Name, line, tick, isOutgoing: true);
    }
}
