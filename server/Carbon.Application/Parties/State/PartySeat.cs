// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Social.Parties;
using Carbon.Contracts.Social;

namespace Carbon.Application.Parties.State;

/// <summary>One seat of a party: who has it, and for how long it is held while they are away.</summary>
internal sealed class PartySeat
{
    public required Guid CharacterId { get; init; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>0 while disconnected.</summary>
    public ulong ConnectionId { get; private set; }

    public DateTimeOffset HeldUntil { get; private set; }

    public PartyVitalsSnapshot LastSent { get; set; }

    public bool IsOnline => this.ConnectionId != 0UL;

    // The times of the last pings relayed, oldest at _nextPing.
    private readonly DateTimeOffset[] _pings = new DateTimeOffset[SocialLimits.PartyPingsPerWindow];
    private int _nextPing;

    /// <summary>Gives the seat to a connection of its character.</summary>
    public void Claim(ulong connectionId, string name)
    {
        this.ConnectionId = connectionId;
        this.Name = name;
    }

    /// <summary>Keeps the seat of a member who disconnected until <paramref name="until"/>.</summary>
    public void Hold(DateTimeOffset until)
    {
        this.ConnectionId = 0UL;
        this.HeldUntil = until;
    }

    /// <summary>Whether the member is away and the hold ran out.</summary>
    public bool HasLapsed(DateTimeOffset now) => !this.IsOnline && now >= this.HeldUntil;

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
