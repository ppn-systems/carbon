// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Chat moderation and broadcast port consumed by administrative commands (<c>/mute</c>, <c>/unmute</c>, <c>/say</c>, ADR-065).
/// </summary>
public interface IChatModerationService
{
    /// <summary>Mutes an online player by name for <paramref name="duration"/> and persists the moderation state.</summary>
    Task<bool> MutePlayerAsync(string characterName, TimeSpan duration, CancellationToken ct = default);

    /// <summary>Clears an active chat mute on an online player by name.</summary>
    Task<bool> UnmutePlayerAsync(string characterName, CancellationToken ct = default);

    /// <summary>Broadcasts a server announcement line to all connected players.</summary>
    void BroadcastAnnouncement(string senderName, string message);
}
