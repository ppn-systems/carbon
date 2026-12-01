// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Social;

/// <summary>One saved friend of a character (ADR-060). Friendships are stored once per side.</summary>
/// <param name="FriendId">The friend's character id.</param>
/// <param name="FriendName">The friend's character name.</param>
public sealed record FriendRecord(Guid FriendId, string FriendName);
