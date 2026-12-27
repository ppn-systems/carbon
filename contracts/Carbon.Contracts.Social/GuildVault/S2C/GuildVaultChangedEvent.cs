// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildVault.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.GuildVault.S2C;

/// <summary>
/// The guild's level, progress and vault (ADR-085): the reply to every <see cref="GuildVaultCommand"/>, and pushed to
/// the other members looking at the vault after a change. Occupied slots travel as parallel columns.
/// <see cref="SlotCount"/> is 0 when the reply carries no vault (no guild, not at the chest).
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

    /// <summary>Zero-based vault slot of each occupied entry.</summary>
    [SerializeOrder(8)]
    public byte[] SlotIndices { get; set; } = [];

    /// <summary>Item id per occupied entry.</summary>
    [SerializeOrder(9)]
    public ushort[] ItemIds { get; set; } = [];

    /// <summary>Quantity per occupied entry.</summary>
    [SerializeOrder(10)]
    public int[] Quantities { get; set; } = [];

    /// <summary>Remaining durability per occupied entry.</summary>
    [SerializeOrder(11)]
    public float[] Durabilities { get; set; } = [];

    /// <summary>Forge enhancement level per occupied entry.</summary>
    [SerializeOrder(12)]
    public byte[] UpgradeLevels { get; set; } = [];

    /// <summary>Remaining freshness seconds per occupied entry (paused while stored).</summary>
    [SerializeOrder(13)]
    public float[] FreshnessSeconds { get; set; } = [];

    /// <summary>Packed enchantment lines per occupied entry.</summary>
    [SerializeOrder(14)]
    public ulong[] EnchantLines { get; set; } = [];

    /// <summary>Enchantment count per occupied entry.</summary>
    [SerializeOrder(15)]
    public byte[] EnchantCounts { get; set; } = [];

    /// <summary>Socketed gems per occupied entry (ADR-093).</summary>
    [SerializeOrder(16)]
    public ushort[] Sockets { get; set; } = [];
}
