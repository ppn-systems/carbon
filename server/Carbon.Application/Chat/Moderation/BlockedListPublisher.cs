// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Chat;

namespace Carbon.Application.Chat.Moderation;

/// <summary>Sends a player the list of names they block (ADR-066).</summary>
internal sealed class BlockedListPublisher(ChatRoster roster, IChatOutboundSink sink)
{
    /// <summary>Sends the list to whoever plays the character this moderation belongs to.</summary>
    public void Publish(ChatModeration moderation)
    {
        foreach (KeyValuePair<ulong, ChatMember> kvp in roster.Members)
        {
            if (kvp.Value.Moderation == moderation)
            {
                this.Publish(kvp.Value);
            }
        }
    }

    public void Publish(ChatMember member)
    {
        string[] names = member.Moderation.BlockedNames();
        Array.Sort(names, StringComparer.OrdinalIgnoreCase);
        sink.SendBlockedListChangedEvent(member.ConnectionId, names);
    }
}
