// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Economy.Bounties;

/// <summary>
/// Deals the contracts of a day. The roll is keyed by a server secret, so it lives with the server (ADR-026) and
/// <see cref="BountyDay"/> only asks for it.
/// </summary>
public interface IBountyDealer
{
    /// <summary>The stamp of a board of <paramref name="dayNumber"/> that is new in this run, never zero.</summary>
    ushort StampFor(int dayNumber);

    /// <summary>Fills the contracts of a character's day at a turn and a stamp.</summary>
    void FillCharacterContracts(Guid characterId, int dayNumber, int turnNumber, ushort stamp, Span<BountyContractTemplate> destination);

    /// <summary>The contract of <paramref name="slot"/> as it was accepted, whatever the pools offer now.</summary>
    BountyContractTemplate AsAccepted(int slot, BountyContractTemplate rolled, ushort targetId, ushort requiredCount);
}
