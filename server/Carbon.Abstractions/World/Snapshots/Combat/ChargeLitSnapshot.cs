// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Snapshots.Combat;

/// <summary>A charge that was lit: thrown from where to where, how far its blast reaches and when it goes off.</summary>
public readonly record struct ChargeLitSnapshot(float FromX, float FromY, float X, float Y, float ReachTiles, ulong BlastTick);
