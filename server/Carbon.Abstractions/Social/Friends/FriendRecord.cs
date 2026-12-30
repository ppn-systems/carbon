// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Social;

namespace Carbon.Abstractions.Social.Friends;

/// <summary>One saved friend of a character (ADR-060, ADR-066). Friendships are stored once per side.</summary>
/// <param name="FriendId">The friend's character id.</param>
/// <param name="FriendName">The friend's character name.</param>
/// <param name="Power">The friend's last known character power.</param>
/// <param name="ClassId">The friend's class id byte (<c>255</c> when unknown).</param>
/// <param name="LastOnlineUnixSeconds">Unix timestamp in seconds when last seen offline, or <c>0</c> if unknown.</param>
public sealed record FriendRecord(
    Guid FriendId,
    string FriendName,
    ulong Power = CharacterPower.Floor,
    byte ClassId = 255,
    long LastOnlineUnixSeconds = 0L);
