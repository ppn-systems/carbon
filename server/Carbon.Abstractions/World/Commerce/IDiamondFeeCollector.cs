// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Commerce;

/// <summary>Charges a player's diamonds for a service outside the world lock (the World chat fee, ADR-058).</summary>
public interface IDiamondFeeCollector
{
    /// <summary>
    /// Queues a debit that the next world tick applies under the world lock: all of <paramref name="diamonds"/> or nothing.
    /// A successful debit sends the player their new balance and is saved with the character.
    /// </summary>
    /// <param name="connectionId">The paying player's connection.</param>
    /// <param name="diamonds">The fee (positive).</param>
    /// <returns><see langword="true"/> when charged; <see langword="false"/> when the balance is short or the player is not in a world.</returns>
    ValueTask<bool> TryChargeDiamondsAsync(ulong connectionId, long diamonds);
}
