// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Environment.S2C;

/// <summary>
/// Authoritative world day-time and weather snapshot synchronized from server to clients (ADR-065).
/// Allows <c>/time</c> and <c>/weather</c> changes without mutating the monotonic simulation tick.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class WorldEnvironmentChangedEvent : PacketBase<WorldEnvironmentChangedEvent>, IPacketStaticOpcode
{
    /// <summary>Sentinel value for <see cref="MoonPhaseOverride"/> indicating the natural lunar calendar controls the moon phase.</summary>
    public const byte AutoMoonPhase = 0;

    /// <summary>Encodes an optional <see cref="MoonPhase"/> override as a wire byte (<c>0</c> = auto, <c>1..8</c> = phase + 1).</summary>
    public static byte EncodeMoonPhaseOverride(MoonPhase? phase) =>
        phase is MoonPhase m ? (byte)((byte)m + 1) : AutoMoonPhase;

    /// <summary>Decodes an explicit <see cref="MoonPhase"/> from <see cref="MoonPhaseOverride"/> when set.</summary>
    public static bool TryDecodeMoonPhaseOverride(byte raw, out MoonPhase phase)
    {
        if (raw is >= 1 and <= 8)
        {
            phase = (MoonPhase)(raw - 1);
            return true;
        }

        phase = MoonPhase.FullMoon;
        return false;
    }

    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.WorldEnvironmentChangedEvent;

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

    /// <summary>Active or upcoming special nocturnal event (ADR-068).</summary>
    [SerializeOrder(6)]
    public NightEventKind ActiveNightEvent { get; set; }

    /// <summary>Lifecycle phase of <see cref="ActiveNightEvent"/> (ADR-068).</summary>
    [SerializeOrder(7)]
    public NightEventPhase NightEventPhase { get; set; }

    /// <summary>Whether an admin holds the moon at <see cref="MoonPhaseOverride"/> instead of the lunar calendar (ADR-068).</summary>
    [SerializeOrder(8)]
    public bool HasMoonPhaseOverride { get; set; }

    /// <summary>The held phase; read only with <see cref="HasMoonPhaseOverride"/>.</summary>
    [SerializeOrder(9)]
    public MoonPhase MoonPhaseOverride { get; set; }

    /// <summary>
    /// Whether the schedule of the present period has rain or a storm, which is what waters farm plots; under
    /// <c>/weather</c> it can differ from <see cref="Weather"/> (ADR-117).
    /// </summary>
    [SerializeOrder(10)]
    public bool ScheduleRains { get; set; }
}
