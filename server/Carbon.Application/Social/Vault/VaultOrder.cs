// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Vault;
using Carbon.Items.Containers;

namespace Carbon.Application.Social.Vault;

/// <summary>One verb asked of the vault with what that verb names; the rest says nothing.</summary>
/// <param name="Action">What to do.</param>
internal readonly record struct VaultOrder(GuildVaultAction Action)
{
    public int VaultSlot { get; init; } = StackTransfer.AnySlot;

    public int BagSlot { get; init; } = StackTransfer.AnySlot;

    public ushort Quantity { get; init; }

    public ushort ExpectedItemId { get; init; }

    public long Gold { get; init; }
}
