// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildVault.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.GuildVault.C2S;

/// <summary>
/// Moves a vault stack into the bag (ADR-085). The server answers with a <see cref="GuildVaultChangedEvent"/> after the
/// change is saved, and sends a <see cref="GuildVaultLogChangedEvent"/> after an open or a change.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class WithdrawFromGuildVault : PacketBase<WithdrawFromGuildVault>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.WithdrawFromGuildVault;

    /// <summary>Vault slot of the stack.</summary>
    [SerializeOrder(0)]
    public byte VaultSlot { get; set; }

    /// <summary>The <see cref="BagSlot"/> that names none.</summary>
    public const ushort AnyBagSlot = ushort.MaxValue;

    /// <summary>Bag slot to put it in, or <see cref="AnyBagSlot"/>.</summary>
    [SerializeOrder(1)]
    public ushort BagSlot { get; set; }

    /// <summary>Units to move; 0 moves the whole stack.</summary>
    [SerializeOrder(2)]
    public ushort Quantity { get; set; }

    /// <summary>Item the vault slot must still hold; 0 is any.</summary>
    [SerializeOrder(3)]
    public ushort ExpectedItemId { get; set; }
}
