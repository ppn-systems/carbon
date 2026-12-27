// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Desktop.Abstractions.World.Parties;

/// <summary>Parties (ADR-101): what the client asks for, and what the server last said.</summary>
public interface IPartySession
{
    /// <summary>Gets the party the local player is in; null when in none.</summary>
    PartyView? Current { get; }

    /// <summary>Invites a player by name.</summary>
    bool TryInvite(string targetName);

    /// <summary>Leaves the party.</summary>
    bool TryLeave();

    /// <summary>Leader: removes a member.</summary>
    bool TryKick(string targetName);

    /// <summary>Leader: hands the lead to a member.</summary>
    bool TryPromote(string targetName);

    /// <summary>Leader: ends the party.</summary>
    bool TryDisband();

    /// <summary>Gets the pings shown now, one per sender (ADR-122 D5). The same list until a ping arrives or runs out.</summary>
    IReadOnlyList<PartyPingView> Pings { get; }

    /// <summary>Gets a number that changes with every ping received, for the sound.</summary>
    uint PingSerial { get; }

    /// <summary>Pings a tile for the party.</summary>
    /// <param name="tileX">Tile X.</param>
    /// <param name="tileY">Tile Y.</param>
    /// <param name="kind">What the ping says.</param>
    /// <returns><see langword="true"/> when it was sent: in a party and connected.</returns>
    bool TryPing(int tileX, int tileY, PartyPingKind kind);
}
