// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Seasons;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Environment.S2C;

/// <summary>
/// The seasonal event that is running (ADR-109). The server pushes it to a player who enters a world and to every
/// player when the event starts, ends or is switched by an administrator; nothing answers it. The client draws the
/// event from this packet alone and never from its own clock.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SeasonChangedEvent : PacketBase<SeasonChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.SeasonChangedEvent;

    /// <summary>The running event, or <see cref="SeasonKind.None"/>.</summary>
    [SerializeOrder(0)]
    public SeasonKind Season { get; set; }

    /// <summary>Unix time in seconds at which the event ends; 0 when none runs or an administrator switched it on.</summary>
    [SerializeOrder(1)]
    public long EndsAtUnixSeconds { get; set; }
}
