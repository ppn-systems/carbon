// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;

namespace Carbon.Desktop.Abstractions.World.Parties;

/// <summary>Parties (ADR-101): what the client asks for, and what the server last said.</summary>
public interface IPartySession
{
    /// <summary>Gets the party the local player is in; null when in none.</summary>
    PartyView? Current { get; }

    /// <summary>Sends an intent to the server.</summary>
    /// <param name="action">Invite, leave, remove, promote or disband.</param>
    /// <param name="targetName">The other player (invite, remove, promote).</param>
    /// <returns><see langword="true"/> when it was sent.</returns>
    bool TrySend(PartyAction action, string targetName);
}
