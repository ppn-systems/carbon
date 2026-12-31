// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Social.Parties;
using Carbon.Application.Parties;
using Carbon.Application.World.Core;

namespace Carbon.Application.World.Parties;

/// <summary>Sends the party vitals every half second of ticks, rounded up, so never more than twice a second (ADR-101).</summary>
/// <param name="heartbeat">What sends them; the host fills it where it runs parties.</param>
/// <param name="vitals">Reads the vitals of a connection from the world that holds it.</param>
internal sealed class PartyPulse(Late<PartyHeartbeat> heartbeat, PartyVitalsReader vitals)
{
    private int _ticks;

    /// <summary>Counts one tick and sends when the half second is full. Call outside every world lock.</summary>
    public void Step(ushort tickRate)
    {
        if (heartbeat.OrNull is { } parties && ++_ticks >= (tickRate + 1) / 2)
        {
            _ticks = 0;
            parties.Pulse(vitals);
        }
    }
}
