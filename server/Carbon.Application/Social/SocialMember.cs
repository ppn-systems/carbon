// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Application.Social;

/// <summary>One online player as friends and guilds see them (ADR-060). Guarded by the service's gate.</summary>
internal sealed class SocialMember(ulong connectionId, Guid characterId, string name)
{
    public ulong ConnectionId { get; } = connectionId;

    public Guid CharacterId { get; } = characterId;

    public string Name { get; } = name;

    /// <summary>Gets the friends: character id to name.</summary>
    public Dictionary<Guid, string> Friends { get; } = [];

    /// <summary>Gets or sets whether the saved friend list was loaded.</summary>
    public bool FriendsLoaded { get; set; }

    public SocialRequestLimiter Requests { get; } = new();
}
