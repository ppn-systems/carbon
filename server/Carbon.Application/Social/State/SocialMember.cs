// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social.Friends;
using Carbon.Contracts.Social.Guilds;
using Carbon.Social;

namespace Carbon.Application.Social.State;

/// <summary>One online player as friends and guilds see them (ADR-060, ADR-066). Guarded by the service's gate.</summary>
internal sealed class SocialMember(ulong connectionId, Guid characterId, string name, ulong power = CharacterPower.Floor, byte classId = 255)
{
    public ulong ConnectionId { get; } = connectionId;

    public Guid CharacterId { get; } = characterId;

    public string Name { get; } = name;

    public ulong Power { get; set; } = power;

    public byte ClassId { get; set; } = classId;

    /// <summary>Gets the friends: character id to cached record.</summary>
    public Dictionary<Guid, FriendRecord> Friends { get; } = [];

    /// <summary>Gets or sets whether the saved friend list was loaded.</summary>
    public bool FriendsLoaded { get; set; }

    /// <summary>Gets or sets whether a read of the friend list is running.</summary>
    public bool FriendsReading { get; set; }

    public SocialRateLimiter Requests { get; } = new();

    public string LastDirectoryQuery { get; set; } = string.Empty;

    public GuildDirectorySort LastDirectorySort { get; set; }

    public ushort LastDirectoryPage { get; set; }
}
