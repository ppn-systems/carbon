// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Social;

/// <summary>A player's friend list payload pushed to the outbound sink (ADR-066).</summary>
/// <param name="Names">Friends' character names.</param>
/// <param name="Online"><c>1</c> when online, else <c>0</c>.</param>
/// <param name="Levels">Each friend's character level.</param>
/// <param name="ClassIds">Each friend's class id byte.</param>
/// <param name="LastOnlineUnixSeconds">Last online timestamp in Unix seconds when offline, or <c>0</c>.</param>
public sealed record FriendListView(
    string[] Names,
    byte[] Online,
    ushort[] Levels,
    byte[] ClassIds,
    long[] LastOnlineUnixSeconds);
