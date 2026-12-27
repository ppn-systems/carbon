// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Smelting.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Smelting.S2C;

/// <summary>
/// The contents and smelt progress of one furnace (ADR-053), sent to the players watching it: as the answer to
/// <see cref="OpenFurnace"/> and <see cref="TransferFurnaceItem"/>, and whenever a smelt starts,
/// completes or stops. Between updates the client advances <see cref="ProgressSeconds"/> on its own clock while
/// <see cref="IsLit"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FurnaceChangedEvent : PacketBase<FurnaceChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.FurnaceChangedEvent;

    /// <summary><see cref="OpStatus.Ok"/>, or why the request this answers was refused (the contents are still current).</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>World tile X of the furnace.</summary>
    [SerializeOrder(1)]
    public int TileX { get; set; }

    /// <summary>World tile Y of the furnace.</summary>
    [SerializeOrder(2)]
    public int TileY { get; set; }

    /// <summary>Item id in the input slot (0 when empty).</summary>
    [SerializeOrder(3)]
    public ushort InputItemId { get; set; }

    /// <summary>Quantity in the input slot.</summary>
    [SerializeOrder(4)]
    public ushort InputCount { get; set; }

    /// <summary>Item id in the fuel slot (0 when empty).</summary>
    [SerializeOrder(5)]
    public ushort FuelItemId { get; set; }

    /// <summary>Quantity in the fuel slot.</summary>
    [SerializeOrder(6)]
    public ushort FuelCount { get; set; }

    /// <summary>Item id in the output slot (0 when empty).</summary>
    [SerializeOrder(7)]
    public ushort OutputItemId { get; set; }

    /// <summary>Quantity in the output slot.</summary>
    [SerializeOrder(8)]
    public ushort OutputCount { get; set; }

    /// <summary>Smelts of fuel burned and not yet spent (the flame meter).</summary>
    [SerializeOrder(9)]
    public ushort FuelCharge { get; set; }

    /// <summary>Smelts the last burned fuel unit gave (a full flame meter).</summary>
    [SerializeOrder(10)]
    public ushort FuelChargeMax { get; set; }

    /// <summary>Seconds into the current smelt.</summary>
    [SerializeOrder(11)]
    public float ProgressSeconds { get; set; }

    /// <summary>Seconds the current smelt takes (0 when nothing is smelting).</summary>
    [SerializeOrder(12)]
    public float SmeltSeconds { get; set; }

    /// <summary>Whether a smelt is burning.</summary>
    [SerializeOrder(13)]
    public bool IsLit { get; set; }
}
