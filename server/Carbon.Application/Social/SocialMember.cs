// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;

namespace Carbon.Application.Social;

/// <summary>One online player as friends and guilds see them (ADR-060, ADR-066). Guarded by the service's gate.</summary>
internal sealed class SocialMember(ulong connectionId, Guid characterId, string name, ushort level = 1, byte classId = 255)
{
    public ulong ConnectionId { get; } = connectionId;

    public Guid CharacterId { get; } = characterId;

    public string Name { get; } = name;

    public ushort Level { get; set; } = level;

    public byte ClassId { get; set; } = classId;

    /// <summary>Gets the friends: character id to cached record.</summary>
    public Dictionary<Guid, FriendRecord> Friends { get; } = [];

    /// <summary>Gets or sets whether the saved friend list was loaded.</summary>
    public bool FriendsLoaded { get; set; }

    public SocialRequestLimiter Requests { get; } = new();

    public string LastDirectoryQuery { get; set; } = string.Empty;

    public GuildDirectorySort LastDirectorySort { get; set; }

    public ushort LastDirectoryPage { get; set; }
}
