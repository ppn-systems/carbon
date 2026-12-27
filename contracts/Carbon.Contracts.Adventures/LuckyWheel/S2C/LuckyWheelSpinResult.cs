// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.LuckyWheel.C2S;
using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.LuckyWheel.S2C;

/// <summary>
/// Server reply to <see cref="LuckyWheelSpinRequest"/> (ADR-082). Inventory slot updates and wallet syncs are staged
/// on the same tick; <see cref="WedgeIndices"/> tells the radial wheel UI which <c>0..N-1</c> wedge(s) to land on and
/// display in the reward tray. On refusal nothing was spent.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class LuckyWheelSpinResult : PacketBase<LuckyWheelSpinResult>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.LuckyWheelSpinResult;

    /// <summary><see cref="OpStatus.Ok"/> when the spin ran; otherwise the refusal status.</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>Detailed refusal reason (<see cref="LuckyWheelError.None"/> on success).</summary>
    [SerializeOrder(1)]
    public LuckyWheelError Error { get; set; }

    /// <summary>Number of spins executed (<c>0</c> on refusal).</summary>
    [SerializeOrder(2)]
    public byte SpinCount { get; set; }

    /// <summary>Zero-based wedge index (<c>lucky_wheel.json → wedges[index]</c>) rolled for each spin.</summary>
    [SerializeOrder(3)]
    public ReadOnlyMemory<byte> WedgeIndices { get; set; }
}
