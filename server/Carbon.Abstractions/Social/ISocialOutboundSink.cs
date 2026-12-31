// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social.Friends;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.Social.Vault;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Abstractions.Social;

/// <summary>Sends friend and guild state (ADR-060, ADR-066), one pooled packet per send shared by its recipients.</summary>
public interface ISocialOutboundSink
{
    /// <summary>Sends a <c>FriendListChangedEvent</c>.</summary>
    /// <param name="connectionId">Recipient.</param>
    /// <param name="view">Friend list with presence and character progression metadata.</param>
    void SendFriendListChangedEvent(ulong connectionId, FriendListView view);

    /// <summary>Sends a <c>FriendPresenceChangedEvent</c>.</summary>
    /// <param name="recipientConnectionIds">Recipients (the friend's online friends).</param>
    /// <param name="shown">The friend as they are now.</param>
    void SendFriendPresenceChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, FriendWire shown);

    /// <summary>Sends a <c>GuildChangedEvent</c>.</summary>
    /// <param name="connectionId">Recipient.</param>
    /// <param name="info">The guild as that recipient sees it.</param>
    void SendGuildChangedEvent(ulong connectionId, GuildInfoView info);

    /// <summary>Sends a <c>GuildTagsChangedEvent</c>.</summary>
    /// <param name="recipientConnectionIds">Recipients.</param>
    /// <param name="replace">Whether the recipients drop every tag they knew first.</param>
    /// <param name="tags">The tags; an empty one clears it.</param>
    void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, GuildTagWire[] tags);

    /// <summary>Sends one page of the ranked guild directory (<c>ListGuildsReply</c>, ADR-066).</summary>
    /// <param name="connectionId">Recipient.</param>
    /// <param name="view">Ranked directory page.</param>
    void SendGuildDirectory(ulong connectionId, GuildDirectoryView view);

    /// <summary>Sends pending join applications (<c>GuildApplicationsChangedEvent</c>, ADR-066) to officers and the leader.</summary>
    /// <param name="recipientConnectionIds">Recipients.</param>
    /// <param name="view">Current pending applications for the guild.</param>
    void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view);

    /// <summary>Sends a <c>GuildVaultChangedEvent</c> (ADR-085).</summary>
    /// <param name="connectionId">Recipient.</param>
    /// <param name="view">The vault as that recipient sees it.</param>
    void SendGuildVaultChangedEvent(ulong connectionId, GuildVaultView view);

    /// <summary>Sends a <c>GuildVaultLogChangedEvent</c> (ADR-085).</summary>
    /// <param name="connectionId">Recipient.</param>
    /// <param name="lines">Newest first.</param>
    void SendGuildVaultLogChangedEvent(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines);
}
