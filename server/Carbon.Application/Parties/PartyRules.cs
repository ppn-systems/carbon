// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Parties;

/// <summary>The party numbers of ADR-101 D1 to D3.</summary>
public sealed record PartyRules
{
    /// <summary>Gets how long an invite stays answerable, in seconds.</summary>
    public float InviteLifetimeSeconds { get; init; } = OfferLifetimes.InvitationSeconds;

    /// <summary>Gets how long a disconnected member keeps the seat, in seconds.</summary>
    public float SeatHoldSeconds { get; init; } = 300f;

    /// <summary>Gets the sharing range in tiles; a member must be closer than this to the monster.</summary>
    public const float ShareRangeTiles = 40f;
}
