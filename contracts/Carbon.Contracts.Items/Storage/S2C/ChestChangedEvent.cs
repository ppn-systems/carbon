// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Storage.S2C;

/// <summary>
/// The contents of one storage chest (ADR-072), pushed to players watching it when opened and on every transfer.
/// Occupied slots travel as parallel columns indexed by <see cref="SlotIndices"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ChestChangedEvent : PacketBase<ChestChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ChestChangedEvent;

    /// <summary><see cref="OpStatus.Ok"/>, or why the request this answers was refused.</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>World tile X of the chest.</summary>
    [SerializeOrder(1)]
    public int TileX { get; set; }

    /// <summary>World tile Y of the chest.</summary>
    [SerializeOrder(2)]
    public int TileY { get; set; }

    /// <summary>Total slot count of the chest (18 for <c>WoodChest</c>).</summary>
    [SerializeOrder(3)]
    public byte Capacity { get; set; }

    /// <summary>Zero-based chest slot index of each occupied entry.</summary>
    [SerializeOrder(4)]
    public byte[] SlotIndices { get; set; } = [];

    /// <summary>Item id per occupied entry.</summary>
    [SerializeOrder(5)]
    public ushort[] ItemIds { get; set; } = [];

    /// <summary>Quantity per occupied entry.</summary>
    [SerializeOrder(6)]
    public int[] Quantities { get; set; } = [];

    /// <summary>Remaining durability per occupied entry.</summary>
    [SerializeOrder(7)]
    public float[] Durabilities { get; set; } = [];

    /// <summary>Forge enhancement level (<c>0..10</c>) per occupied entry.</summary>
    [SerializeOrder(8)]
    public byte[] UpgradeLevels { get; set; } = [];

    /// <summary>Remaining freshness seconds per occupied entry.</summary>
    [SerializeOrder(9)]
    public float[] FreshnessSeconds { get; set; } = [];

    /// <summary>Packed enchantment lines per occupied entry (ADR-052).</summary>
    [SerializeOrder(10)]
    public ulong[] EnchantLines { get; set; } = [];

    /// <summary>Enchantment count per occupied entry (ADR-052).</summary>
    [SerializeOrder(11)]
    public byte[] EnchantCounts { get; set; } = [];

    /// <summary>Socketed gems per occupied entry (ADR-093).</summary>
    [SerializeOrder(12)]
    public ushort[] Sockets { get; set; } = [];
}
