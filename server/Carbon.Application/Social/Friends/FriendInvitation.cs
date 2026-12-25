// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.Social.Friends;

/// <summary>A friend request as its offer carries it.</summary>
internal sealed record FriendInvitation(Guid RequesterId, string RequesterName, Guid TargetId, DateTimeOffset ExpiresAt);
