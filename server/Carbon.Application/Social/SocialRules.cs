// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Social;

/// <summary>Friend and guild tuning (ADR-060). The guild founding cost comes from <c>economy.json → guild</c>.</summary>
public sealed record SocialRules
{
    /// <summary>Gets how many friend requests and guild invites one player may send per window.</summary>
    public int MaxRequests { get; init; } = 5;

    /// <summary>Gets the request window in seconds.</summary>
    public float RequestWindowSeconds { get; init; } = 60f;

    /// <summary>Gets how long a friend request or guild invite stays answerable, in seconds.</summary>
    public float OfferLifetimeSeconds { get; init; } = OfferLifetimes.InvitationSeconds;
}
