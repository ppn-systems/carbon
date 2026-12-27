// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildVault.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.GuildVault.C2S;

/// <summary>
/// Moves a bag stack into the vault (ADR-085). The server answers with a <see cref="GuildVaultChangedEvent"/> after the
/// change is saved, and sends a <see cref="GuildVaultLogChangedEvent"/> after an open or a change.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class DepositInGuildVault : PacketBase<DepositInGuildVault>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.DepositInGuildVault;

    /// <summary>Bag slot of the stack.</summary>
    [SerializeOrder(0)]
    public ushort BagSlot { get; set; }

    /// <summary>The <see cref="VaultSlot"/> that names none.</summary>
    public const byte AnyVaultSlot = byte.MaxValue;

    /// <summary>Vault slot to put it in, or <see cref="AnyVaultSlot"/>.</summary>
    [SerializeOrder(1)]
    public byte VaultSlot { get; set; }

    /// <summary>Units to move; 0 moves the whole stack.</summary>
    [SerializeOrder(2)]
    public ushort Quantity { get; set; }

    /// <summary>Item the bag slot must still hold; 0 is any.</summary>
    [SerializeOrder(3)]
    public ushort ExpectedItemId { get; set; }
}
