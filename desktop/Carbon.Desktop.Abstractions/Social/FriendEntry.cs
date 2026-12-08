// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>One friend as the client shows them (ADR-060, ADR-066): name, online state, level, class, and last online time. Never a location.</summary>
/// <param name="Name">Character name.</param>
/// <param name="Online">Whether the friend is online.</param>
/// <param name="Level">Friend's last known character level.</param>
/// <param name="ClassId">Friend's class id byte (<c>255</c> when unknown).</param>
/// <param name="LastOnlineUnixSeconds">Unix timestamp in seconds when last seen offline, or <c>0</c>.</param>
public readonly record struct FriendEntry(
    string Name,
    bool Online,
    ushort Level = 1,
    byte ClassId = 255,
    long LastOnlineUnixSeconds = 0L);
