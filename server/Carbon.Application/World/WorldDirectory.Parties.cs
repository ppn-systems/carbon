// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Social;
using Carbon.Application.Parties;

namespace Carbon.Application.World;

/// <summary>Gives every world the party roster and steps the parties after the worlds (ADR-101).</summary>
public sealed partial class WorldDirectory
{
    private PartyHeartbeat? _partyHeartbeat;
    private PartyVitalsReader? _readPartyVitals;
    private int _partyPulseTicks;

    /// <summary>Starts parties (boot, before players connect).</summary>
    public void AttachParties(PartyRoster roster, PartyHeartbeat heartbeat)
    {
        ArgumentNullException.ThrowIfNull(roster);
        _partyHeartbeat = heartbeat ?? throw new ArgumentNullException(nameof(heartbeat));
        _readPartyVitals = this.TryReadPartyVitals;
        _riftOffers?.Parties = roster;
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].Parties = roster;
        }
    }

    /// <summary>Reads the vitals of the player on <paramref name="connectionId"/> from the world that holds it.</summary>
    public bool TryReadPartyVitals(ulong connectionId, out PartyVitalsSnapshot vitals) =>
        this.ResolveForConnection(connectionId).TryReadPartyVitals(connectionId, out vitals);

    private void StepParties()
    {
        // Every half second of ticks, rounded up, so vitals never go out more than twice a second.
        if (_partyHeartbeat is not null && ++_partyPulseTicks >= (this.TickRate + 1) / 2)
        {
            _partyPulseTicks = 0;
            _partyHeartbeat.Pulse(_readPartyVitals!);
        }
    }
}
