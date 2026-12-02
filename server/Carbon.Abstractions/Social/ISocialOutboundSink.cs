// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Social;

/// <summary>Sends friend and guild state (ADR-060), one pooled packet per send shared by its recipients.</summary>
public interface ISocialOutboundSink
{
    /// <summary>Sends a <c>FriendList</c>.</summary>
    /// <param name="connectionId">Recipient.</param>
    /// <param name="names">Friends' names.</param>
    /// <param name="online">1 per online friend at the same index.</param>
    void SendFriendList(ulong connectionId, string[] names, byte[] online);

    /// <summary>Sends a <c>FriendPresence</c>.</summary>
    /// <param name="recipientConnectionIds">Recipients (the friend's online friends).</param>
    /// <param name="name">The friend whose presence changed.</param>
    /// <param name="online">Whether they are online now.</param>
    void SendFriendPresence(ReadOnlySpan<ulong> recipientConnectionIds, string name, bool online);

    /// <summary>Sends a <c>GuildInfo</c>.</summary>
    /// <param name="connectionId">Recipient.</param>
    /// <param name="info">The guild as that recipient sees it.</param>
    void SendGuildInfo(ulong connectionId, GuildInfoView info);

    /// <summary>Sends a <c>GuildTagSync</c>.</summary>
    /// <param name="recipientConnectionIds">Recipients.</param>
    /// <param name="replace">Whether the recipients drop every tag they knew first.</param>
    /// <param name="names">Character names.</param>
    /// <param name="tags">Tags at the same index; empty clears one.</param>
    void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, string[] names, string[] tags);
}
