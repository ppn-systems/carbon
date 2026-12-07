// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.S2C;

/// <summary>
/// Authoritative world day-time and weather snapshot synchronized from server to clients (ADR-065).
/// Allows <c>/time</c> and <c>/weather</c> changes without mutating the monotonic simulation tick.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class WorldEnvironmentSync : PacketBase<WorldEnvironmentSync>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.WorldEnvironmentSync;

    /// <summary>Additive signed tick offset applied to <see cref="ServerTick"/> when computing time-of-day.</summary>
    [SerializeOrder(0)]
    public long TimeOffsetTicks { get; set; }

    /// <summary>Whether day-night progression is currently paused.</summary>
    [SerializeOrder(1)]
    public bool IsTimeFrozen { get; set; }

    /// <summary>Authoritative frozen hour in <c>[0, 24)</c> when <see cref="IsTimeFrozen"/> is true.</summary>
    [SerializeOrder(2)]
    public float FrozenHour { get; set; }

    /// <summary>Active atmospheric weather preset.</summary>
    [SerializeOrder(3)]
    public WeatherKind Weather { get; set; }

    /// <summary>Normalized precipitation intensity in <c>[0, 1]</c>.</summary>
    [SerializeOrder(4)]
    public float RainIntensity { get; set; }

    /// <summary>Server simulation tick when this state was sampled.</summary>
    [SerializeOrder(5)]
    public ulong ServerTick { get; set; }
}
