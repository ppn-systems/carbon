// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Thread-safe read-only roster of connected online players for off-lock command resolution (ADR-065).
/// </summary>
public interface IOnlinePlayerRoster
{
    /// <summary>Appends every online player to <paramref name="output"/> without holding any world lock.</summary>
    void CollectOnlinePlayers(List<OnlinePlayerEntry> output);

    /// <summary>Finds an online player by character name (case-insensitive).</summary>
    bool TryFindOnlinePlayer(string name, out OnlinePlayerEntry player);

    /// <summary>Gets the active character name for <paramref name="connectionId"/> if online.</summary>
    bool TryGetCharacterName(ulong connectionId, out string characterName);
}
