// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildVault;

namespace Carbon.Abstractions.Social;

/// <summary>A vault command as it arrived from a client; every field is untrusted.</summary>
/// <param name="Action">What to do.</param>
/// <param name="VaultSlot">Vault slot, 255 for any.</param>
/// <param name="BagSlot">Bag slot, 65535 for any.</param>
/// <param name="Quantity">Units, 0 for the whole stack.</param>
/// <param name="ExpectedItemId">Item the source slot must hold, 0 for any.</param>
/// <param name="Gold">Gold to donate.</param>
public readonly record struct GuildVaultRequest(
    GuildVaultAction Action,
    byte VaultSlot,
    ushort BagSlot,
    ushort Quantity,
    ushort ExpectedItemId,
    long Gold);
