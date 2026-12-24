// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;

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

    // The times of the last pings relayed, oldest at _nextPing.
    private readonly DateTimeOffset[] _pings = new DateTimeOffset[SocialLimits.PartyPingsPerWindow];
    private int _nextPing;

    /// <summary>Counts a ping at <paramref name="now"/>; false when the member already pinged too often.</summary>
    public bool TryTakePing(DateTimeOffset now)
    {
        if (now - _pings[_nextPing] < TimeSpan.FromSeconds(SocialLimits.PartyPingWindowSeconds))
        {
            return false;
        }

        _pings[_nextPing] = now;
        _nextPing = (_nextPing + 1) % _pings.Length;
        return true;
    }
}
