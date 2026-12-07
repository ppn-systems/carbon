// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Thread-safe roster and moderation port exposed by <c>ChatService</c> for off-lock slash commands (ADR-065).
/// </summary>
public interface IChatCommandRoster
{
    /// <summary>Appends every online player to <paramref name="output"/> without holding any world lock.</summary>
    void CollectOnlinePlayers(List<OnlinePlayerEntry> output);

    /// <summary>Finds an online player by character name (case-insensitive).</summary>
    bool TryFindOnlinePlayer(string name, out OnlinePlayerEntry player);

    /// <summary>Gets the active character name for <paramref name="connectionId"/> if online.</summary>
    bool TryGetCharacterName(ulong connectionId, out string characterName);

    /// <summary>Mutes an online player by name for <paramref name="duration"/> and persists the moderation state.</summary>
    Task<bool> MutePlayerAsync(string characterName, TimeSpan duration, CancellationToken ct = default);

    /// <summary>Clears an active chat mute on an online player by name.</summary>
    Task<bool> UnmutePlayerAsync(string characterName, CancellationToken ct = default);

    /// <summary>Broadcasts a server announcement line to all connected players.</summary>
    void BroadcastAnnouncement(string senderName, string message);
}
