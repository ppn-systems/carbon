// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Days.S2C;

/// <summary>
/// Where a player of a singleplayer world stands with sleeping until dawn (ADR-200 D5, D7). The server pushes it when
/// that changes: while the player lies in a bed at night, and as the night is slept.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class NightSleepChangedEvent : PacketBase<NightSleepChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.NightSleepChangedEvent;

    /// <summary>Whether the night can be slept, why not, or how the sleep goes.</summary>
    [SerializeOrder(0)]
    public NightSleepState State { get; set; }
}
