// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Spawning;

/// <summary>What a scan places by.</summary>
/// <param name="Tick">The tick of the scan, which keys the rolls.</param>
/// <param name="IsNight">Whether it is night.</param>
/// <param name="IsBloodMoon">Whether it is a night under a Blood Moon.</param>
/// <param name="Sight">Half extent, on each axis, of what a player sees.</param>
internal readonly record struct SpawnConditions(ulong Tick, bool IsNight, bool IsBloodMoon, float Sight);
