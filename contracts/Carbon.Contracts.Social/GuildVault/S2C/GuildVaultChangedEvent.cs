// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Social.GuildVault.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.GuildVault.S2C;

/// <summary>
/// The guild's level, progress and vault (ADR-085): the reply to every <see cref="GuildVaultCommand"/>, and pushed
/// to the other members looking at the vault after a change. <see cref="SlotCount"/> is 0 when the reply carries no
/// vault (no guild, not at the chest).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class GuildVaultChangedEvent : PacketBase<GuildVaultChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildVaultChangedEvent;

    /// <summary>Why the request was refused, or <see cref="GuildVaultResult.Ok"/>.</summary>
    [SerializeOrder(0)]
    public GuildVaultResult Result { get; set; }

    /// <summary>The request this answers; pushes to other viewers use <see cref="GuildVaultAction.Open"/>.</summary>
    [SerializeOrder(1)]
    public GuildVaultAction Action { get; set; }

    /// <summary>Guild level.</summary>
    [SerializeOrder(2)]
    public byte Level { get; set; }

    /// <summary>Vault slots at this level.</summary>
    [SerializeOrder(3)]
    public byte SlotCount { get; set; }

    /// <summary>Gold the guild has been given in total.</summary>
    [SerializeOrder(4)]
    public long Donated { get; set; }

    /// <summary>Total at which this level started.</summary>
    [SerializeOrder(5)]
    public long LevelGold { get; set; }

    /// <summary>Total at which the next level starts; 0 at the highest level.</summary>
    [SerializeOrder(6)]
    public long NextLevelGold { get; set; }

    /// <summary>Withdrawals the recipient has left today; 255 means unlimited.</summary>
    [SerializeOrder(7)]
    public byte WithdrawalsLeft { get; set; }

    /// <summary>The occupied slots.</summary>
    [SerializeOrder(8)]
    public ItemSlotWire[] Slots { get; set; } = [];
}
