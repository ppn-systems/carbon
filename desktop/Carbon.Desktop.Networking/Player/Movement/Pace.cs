// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.Player.Movement;

/// <summary>What the next tick of the hero takes.</summary>
/// <param name="IsHeld">Whether a status holds them still.</param>
/// <param name="IsMoving">Whether they steer and are free to.</param>
/// <param name="IsAboard">Whether they are in a boat.</param>
/// <param name="IsUnsaddled">Whether a blow threw them from the saddle.</param>
/// <param name="IsRiding">Whether they are in the saddle.</param>
/// <param name="IsSprinting">Whether the meter lets them sprint.</param>
/// <param name="HullSpeed">The boat's speed, 0 without one.</param>
/// <param name="FootSpeed">Their speed on foot.</param>
/// <param name="RideSpeed">Their speed in the saddle, 0 without a mount.</param>
internal readonly record struct Pace(
    bool IsHeld,
    bool IsMoving,
    bool IsAboard,
    bool IsUnsaddled,
    bool IsRiding,
    bool IsSprinting,
    float HullSpeed,
    float FootSpeed,
    float RideSpeed)
{
    /// <summary>Gets the speed the tick is predicted with.</summary>
    public float Speed => this.IsRiding ? this.RideSpeed : this.FootSpeed;
}
