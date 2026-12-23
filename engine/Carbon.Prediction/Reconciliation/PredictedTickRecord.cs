// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Simulation.ECS.Components;

namespace Carbon.Prediction.Reconciliation;

/// <summary>
/// Records a single locally predicted simulation tick and its input for potential server reconciliation replay.
/// </summary>
/// <param name="Tick">Client simulation tick index.</param>
/// <param name="MoveDirection">Directional input applied during this tick.</param>
/// <param name="BaseSpeed">Base speed in world units per second.</param>
/// <param name="PredictedPosition">Resulting locally predicted world position.</param>
/// <param name="PredictedVelocity">Resulting locally predicted linear velocity.</param>
/// <param name="Jump">Whether jump input was triggered during this tick.</param>
/// <param name="HasPreJumpSnapshot">Whether <paramref name="PreJumpState"/> and <paramref name="PreColliderMask"/> hold a valid pre-tick snapshot.</param>
/// <param name="PreJumpState">Jump component state captured immediately before stepping this tick.</param>
/// <param name="PreColliderMask">Collider terrain mask captured immediately before stepping this tick.</param>
/// <param name="RideSpeed">Speed this tick has in the saddle (ADR-105): the walking speed under the same modifiers times the mount,
/// 0 when no mount is held. Kept apart from <paramref name="BaseSpeed"/>, which may be a sprint and never multiplies.</param>
/// <param name="Unsaddled">Whether a hit is known to have thrown the rider off by this tick.</param>
/// <param name="HullSpeed">Speed multiplier of the boat held on this tick (ADR-094), replayed with it.</param>
public readonly record struct PredictedTickRecord(
    uint Tick,
    Vector2 MoveDirection,
    float BaseSpeed,
    Vector2 PredictedPosition,
    Vector2 PredictedVelocity,
    bool Jump = false,
    bool HasPreJumpSnapshot = false,
    JumpComponent PreJumpState = default,
    uint PreColliderMask = uint.MaxValue,
    float HullSpeed = 0f,
    float RideSpeed = 0f,
    bool Unsaddled = false)
{
    /// <summary>Gets the speed this tick is replayed at: <see cref="RideSpeed"/> with a mount held, unless thrown off.</summary>
    public float Speed => this.RideSpeed > 0f && !this.Unsaddled ? this.RideSpeed : this.BaseSpeed;
}
