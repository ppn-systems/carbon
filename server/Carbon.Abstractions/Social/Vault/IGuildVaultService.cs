// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.Social.Vault;

/// <summary>
/// What is asked of a guild's vault (ADR-085), one method per verb. Each completes when its reply is queued, which is
/// after the outcome is saved. Thread-safe: called from network threads; every value is untrusted.
/// </summary>
public interface IGuildVaultService
{
    /// <summary>Opens the vault.</summary>
    /// <param name="connectionId">The sender's connection.</param>
    /// <returns>A task that completes when the reply is queued.</returns>
    ValueTask OpenAsync(ulong connectionId);

    /// <summary>Puts a bag stack in.</summary>
    /// <param name="connectionId">The sender's connection.</param>
    /// <param name="bagSlot">Bag slot of the stack.</param>
    /// <param name="vaultSlot">Vault slot to put it in; <c>StackTransfer.AnySlot</c> names none.</param>
    /// <param name="quantity">Units, 0 for the whole stack.</param>
    /// <param name="expectedItemId">Item the bag slot must hold, 0 for any.</param>
    /// <returns>A task that completes when the reply is queued.</returns>
    ValueTask DepositAsync(ulong connectionId, int bagSlot, int vaultSlot, ushort quantity, ushort expectedItemId);

    /// <summary>Takes a vault stack out.</summary>
    /// <param name="connectionId">The sender's connection.</param>
    /// <param name="vaultSlot">Vault slot of the stack.</param>
    /// <param name="bagSlot">Bag slot to put it in; <c>StackTransfer.AnySlot</c> names none.</param>
    /// <param name="quantity">Units, 0 for the whole stack.</param>
    /// <param name="expectedItemId">Item the vault slot must hold, 0 for any.</param>
    /// <returns>A task that completes when the reply is queued.</returns>
    ValueTask WithdrawAsync(ulong connectionId, int vaultSlot, int bagSlot, ushort quantity, ushort expectedItemId);

    /// <summary>Gives gold to the guild.</summary>
    /// <param name="connectionId">The sender's connection.</param>
    /// <param name="gold">Gold to donate.</param>
    /// <returns>A task that completes when the reply is queued.</returns>
    ValueTask DonateAsync(ulong connectionId, long gold);
}
