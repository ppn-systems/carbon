// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildVault;

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>
/// The guild vault (ADR-085): sends the player's intent and keeps what the server pushed while the vault window is wanted.
/// Every rule is the server's.
/// </summary>
public interface IGuildVaultSession
{
    /// <summary>Gets the open vault, or <see langword="null"/>.</summary>
    GuildVaultContents? Active { get; }

    /// <summary>Asks to open the vault at the guild chest.</summary>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryOpen();

    /// <summary>Stops showing the vault; later pushes are ignored.</summary>
    void Close();

    /// <summary>Puts a bag stack in the vault.</summary>
    /// <param name="vaultSlot">Target slot, or 255 for any.</param>
    /// <param name="bagSlot">Source bag slot.</param>
    /// <param name="itemId">Item the player saw there.</param>
    /// <param name="quantity">How many to put, or 0 for the whole stack.</param>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryDeposit(byte vaultSlot, ushort bagSlot, ushort itemId, ushort quantity = 0);

    /// <summary>Takes a vault stack.</summary>
    /// <param name="vaultSlot">Source slot.</param>
    /// <param name="bagSlot">Preferred bag slot, or 65535 for any.</param>
    /// <param name="itemId">Item the player saw there.</param>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryWithdraw(byte vaultSlot, ushort bagSlot, ushort itemId);

    /// <summary>Gives gold to the guild; it cannot be taken back.</summary>
    /// <param name="gold">Amount.</param>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryDonate(long gold);

    /// <summary>Gets the newest refusal once.</summary>
    /// <returns>The refusal, or <see cref="GuildVaultResult.Ok"/> when there is none.</returns>
    GuildVaultResult TryTakeRefusal();
}
