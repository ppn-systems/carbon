// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Friends;

namespace Carbon.Abstractions.Social.Friends;

/// <summary>A player's friend list payload pushed to the outbound sink (ADR-066).</summary>
/// <param name="Friends">The friends as the list shows them.</param>
public sealed record FriendListView(FriendWire[] Friends);
