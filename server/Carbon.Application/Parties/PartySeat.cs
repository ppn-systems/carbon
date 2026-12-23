// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Social;

namespace Carbon.Application.Parties;

/// <summary>One seat of a party.</summary>
internal sealed class PartySeat
{
    public Guid CharacterId { get; init; }

    public string Name { get; set; } = string.Empty;

    /// <summary>0 while disconnected.</summary>
    public ulong ConnectionId { get; set; }

    public DateTimeOffset HeldUntil { get; set; }

    public PartyVitalsSnapshot LastSent { get; set; }
}
