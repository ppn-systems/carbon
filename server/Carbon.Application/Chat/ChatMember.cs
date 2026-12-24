// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;

namespace Carbon.Application.Chat;

/// <summary>
/// One online player as chat sees them (ADR-058): identity, rate state and block list. Lock <see cref="Gate"/> before
/// touching <see cref="Rate"/> or <see cref="Blocked"/>.
/// </summary>
internal sealed class ChatMember(ulong connectionId, Guid characterId, string name, ulong networkId)
{
    public Lock Gate { get; } = new();

    public ulong ConnectionId { get; } = connectionId;

    public Guid CharacterId { get; } = characterId;

    public string Name { get; } = name;

    public ulong NetworkId { get; set; } = networkId;

    public ChatRateLimiter Rate { get; } = new();

    public HashSet<string> Blocked { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets or sets the account, or empty when the server does not say.</summary>
    public Guid AccountId { get; set; }

    /// <summary>Gets or sets the lines kept for <c>/report</c>. Lock <see cref="Gate"/>.</summary>
    public RecentChatLines Lines { get; set; } = new();

    /// <summary>Gets or sets whether the saved moderation row was applied (or the load finished without one).</summary>
    public bool IsModerationLoaded { get; set; }

    /// <summary>Gets whether this member blocked <paramref name="name"/>.</summary>
    public bool IsBlocking(string name)
    {
        lock (this.Gate)
        {
            return this.Blocked.Count > 0 && this.Blocked.Contains(name);
        }
    }
}
