// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;

namespace Carbon.Abstractions.World;

/// <summary>
/// Immutable snapshot of a world's authoritative time-of-day offset, freeze state, and atmospheric weather (ADR-065).
/// </summary>
public readonly record struct WorldEnvironmentSnapshot(
    long TimeOffsetTicks,
    bool IsTimeFrozen,
    float FrozenHour,
    WeatherKind Weather,
    float RainIntensity,
    ulong ServerTick);
