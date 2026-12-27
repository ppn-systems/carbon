// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildVault.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.GuildVault.C2S;

/// <summary>
/// One guild vault request (ADR-085). The server answers every one with a <see cref="GuildVaultChangedEvent"/> after the
/// change is saved, and sends a <see cref="GuildVaultLogChangedEvent"/> after an open or a change.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class GuildVaultCommand : PacketBase<GuildVaultCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildVaultCommand;

    /// <summary>What to do.</summary>
    [SerializeOrder(0)]
    public GuildVaultAction Action { get; set; }

    /// <summary>Vault slot: the source of a withdraw, or the target of a deposit (255 = any).</summary>
    [SerializeOrder(1)]
    public byte VaultSlot { get; set; }

    /// <summary>Bag slot: the source of a deposit, or the target of a withdraw (65535 = any).</summary>
    [SerializeOrder(2)]
    public ushort BagSlot { get; set; }

    /// <summary>Units to move; 0 moves the whole stack.</summary>
    [SerializeOrder(3)]
    public ushort Quantity { get; set; }

    /// <summary>Item the source slot must still hold (0 = any).</summary>
    [SerializeOrder(4)]
    public ushort ExpectedItemId { get; set; }

    /// <summary>Gold to donate.</summary>
    [SerializeOrder(5)]
    public long Gold { get; set; }
}
