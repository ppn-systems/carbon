// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Farming.S2C;

/// <summary>
/// The state of farm plots (ADR-103 D8): the server pushes one plot to the players who can see it when it changes, and
/// sends the plots of a chunk, at most <see cref="MaxPlots"/> per packet, when a player asks for the chunk. Nothing
/// answers it. The arrays have the same length. Between packets the client counts growth itself: a plot grows while
/// watered, while it has <see cref="FlagSprinkled"/>, or while it rains on a plot without <see cref="FlagRoofed"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FarmPlotsChangedEvent : PacketBase<FarmPlotsChangedEvent>, IPacketStaticOpcode
{
    /// <summary>Plots in one packet.</summary>
    public const int MaxPlots = 64;

    /// <summary>The plot is under a roof, so rain does not water it.</summary>
    public const byte FlagRoofed = 1;

    /// <summary>The plot is gone.</summary>
    public const byte FlagRemoved = 2;

    /// <summary>A sprinkler waters the plot, so it stays wet (ADR-125).</summary>
    public const byte FlagSprinkled = 4;

    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.FarmPlotsChangedEvent;

    /// <summary>World tile X of each plot.</summary>
    [SerializeOrder(0)]
    public int[] TileXs { get; set; } = [];

    /// <summary>World tile Y of each plot.</summary>
    [SerializeOrder(1)]
    public int[] TileYs { get; set; } = [];

    /// <summary>The <see cref="CropKind"/> of each plot.</summary>
    [SerializeOrder(2)]
    public byte[] Crops { get; set; } = [];

    /// <summary>PlotFlags of each plot.</summary>
    [SerializeOrder(3)]
    public byte[] PlotFlags { get; set; } = [];

    /// <summary>Seconds of growth each crop has had.</summary>
    [SerializeOrder(4)]
    public int[] GrownSeconds { get; set; } = [];

    /// <summary>Seconds each plot stays watered.</summary>
    [SerializeOrder(5)]
    public int[] WateredSeconds { get; set; } = [];
}
