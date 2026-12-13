// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.World.Bounties;

/// <summary>
/// Client-side view and actions for the daily bounty board (ADR-077).
/// </summary>
public interface IWorldBountyView
{
    /// <summary>Gets the world day number of the currently cached contracts.</summary>
    int DayNumber { get; }

    /// <summary>Gets the current daily bounty contracts.</summary>
    IReadOnlyList<BountyContractView> Contracts { get; }

    /// <summary>Requests a fresh bounty board snapshot from the server.</summary>
    bool TryQuery(int tileX = 0, int tileY = 0);

    /// <summary>Accepts the contract in <paramref name="slotIndex"/>.</summary>
    bool TryAccept(byte slotIndex, int tileX = 0, int tileY = 0);

    /// <summary>Claims rewards (or delivers items) for the contract in <paramref name="slotIndex"/>.</summary>
    bool TryClaim(byte slotIndex, int tileX = 0, int tileY = 0);

    /// <summary>Abandons the active contract in <paramref name="slotIndex"/>.</summary>
    bool TryAbandon(byte slotIndex, int tileX = 0, int tileY = 0);
}
