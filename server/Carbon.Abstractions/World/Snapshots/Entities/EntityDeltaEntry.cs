// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Abstractions.World.Snapshots.Entities;

/// <summary>
/// Per-entity delta slice collected inside a tick's AoI snapshot batch.
/// </summary>
/// <param name="NetworkId">Entity network ID.</param>
/// <param name="PositionX">World X coordinate.</param>
/// <param name="PositionY">World Y coordinate.</param>
/// <param name="VelocityX">Linear X velocity.</param>
/// <param name="VelocityY">Linear Y velocity.</param>
/// <param name="CurrentHealth">Current health points.</param>
/// <param name="JumpHeight">Current visual airborne height offset above ground.</param>
/// <param name="VisualEffects">Packed <see cref="Carbon.Contracts.Entities.Presence.ActorVisualEffectMask"/> visual flags.</param>
public readonly record struct EntityDeltaEntry(
    ulong NetworkId,
    float PositionX,
    float PositionY,
    float VelocityX,
    float VelocityY,
    float CurrentHealth,
    float JumpHeight = 0f,
    ushort VisualEffects = 0);
