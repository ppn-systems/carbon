// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.Chat;

/// <summary>A player's requests to block and unblock others (ADR-058). Thread-safe.</summary>
public interface IChatBlockRequests
{
    /// <summary>Blocks or unblocks a player by name and saves the list.</summary>
    /// <param name="connectionId">The blocking player's connection.</param>
    /// <param name="targetName">The player to block or unblock.</param>
    /// <param name="block"><see langword="true"/> to block.</param>
    /// <returns>A task that completes when the change was applied.</returns>
    ValueTask SetBlockedAsync(ulong connectionId, string? targetName, bool block);
}
