// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Commerce;

/// <summary>Charges a player's gold for a service outside the world lock (founding a guild, ADR-060).</summary>
public interface IGoldFeeCollector
{
    /// <summary>
    /// Queues a debit that the next world tick applies under the world lock: all of <paramref name="gold"/> or nothing.
    /// A successful debit sends the player their new balance and is saved with the character.
    /// </summary>
    /// <param name="connectionId">The paying player's connection.</param>
    /// <param name="gold">The cost (positive).</param>
    /// <returns><see langword="true"/> when charged; <see langword="false"/> when the balance is short or the player is not in a world.</returns>
    ValueTask<bool> TryChargeGoldAsync(ulong connectionId, long gold);
}
