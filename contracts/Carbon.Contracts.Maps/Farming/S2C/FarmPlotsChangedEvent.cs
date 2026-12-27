// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Farming.S2C;

/// <summary>
/// The state of farm plots (ADR-103 D8): the server pushes one plot to the players who can see it when it changes, and
/// sends the plots of a chunk, at most <see cref="MaxPlots"/> per packet, when a player asks for the chunk. Nothing
/// answers it. Between packets the client counts growth itself: a plot grows while
/// watered, while it has <see cref="FarmPlotMarks.Sprinkled"/>, or while it rains on a plot without <see cref="FarmPlotMarks.Roofed"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FarmPlotsChangedEvent : PacketBase<FarmPlotsChangedEvent>, IPacketStaticOpcode
{
    /// <summary>Plots in one packet.</summary>
    public const int MaxPlots = 64;

    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.FarmPlotsChangedEvent;

    /// <summary>The plots, at most <see cref="MaxPlots"/>.</summary>
    [SerializeOrder(0)]
    public FarmPlotWire[] Plots { get; set; } = [];
}
