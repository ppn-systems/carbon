// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Abstractions.Social;

/// <summary>Sends friend and guild state (ADR-060, ADR-066), one pooled packet per send shared by its recipients.</summary>
public interface ISocialOutboundSink
{
    /// <summary>Sends a <c>FriendList</c>.</summary>
    /// <param name="connectionId">Recipient.</param>
    /// <param name="view">Friend list with presence and character progression metadata.</param>
    void SendFriendList(ulong connectionId, FriendListView view);

    /// <summary>Sends a <c>FriendPresence</c>.</summary>
    /// <param name="recipientConnectionIds">Recipients (the friend's online friends).</param>
    /// <param name="name">The friend whose presence changed.</param>
    /// <param name="online">Whether they are online now.</param>
    /// <param name="power">Current character power.</param>
    /// <param name="classId">Character class id byte.</param>
    /// <param name="lastOnlineUnixSeconds">Last online timestamp in Unix seconds when going offline, else <c>0</c>.</param>
    void SendFriendPresence(
        ReadOnlySpan<ulong> recipientConnectionIds,
        string name,
        bool online,
        ulong power,
        byte classId,
        long lastOnlineUnixSeconds);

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

    /// <summary>Sends one page of the ranked guild directory (<c>GuildDirectorySync</c>, ADR-066).</summary>
    /// <param name="connectionId">Recipient.</param>
    /// <param name="view">Ranked directory page.</param>
    void SendGuildDirectory(ulong connectionId, GuildDirectoryView view);

    /// <summary>Sends pending join applications (<c>GuildApplicationsSync</c>, ADR-066) to officers and the leader.</summary>
    /// <param name="recipientConnectionIds">Recipients.</param>
    /// <param name="view">Current pending applications for the guild.</param>
    void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view);

    /// <summary>Sends a <c>GuildVaultStatus</c> (ADR-085).</summary>
    /// <param name="connectionId">Recipient.</param>
    /// <param name="view">The vault as that recipient sees it.</param>
    void SendGuildVaultStatus(ulong connectionId, GuildVaultView view);

    /// <summary>Sends a <c>GuildVaultLog</c> (ADR-085).</summary>
    /// <param name="connectionId">Recipient.</param>
    /// <param name="lines">Newest first.</param>
    void SendGuildVaultLog(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines);
}
