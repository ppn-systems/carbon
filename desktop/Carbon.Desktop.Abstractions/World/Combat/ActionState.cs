// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>
/// Captures the active client-side action animation state for the local player.
/// </summary>
/// <param name="Kind">Action kind being animated.</param>
/// <param name="DurationSeconds">Total animation duration in seconds.</param>
/// <param name="RemainingSeconds">Remaining seconds before completion.</param>
/// <param name="AimDirection">Normalized direction of the swing/strike.</param>
/// <param name="EquippedItemId">Equipped item ID at the moment the action began.</param>
/// <param name="ComboStep">Combo step (0-based, see <see cref="AttackComboCounter"/>).</param>
/// <param name="ImpactDistance">How far along the aim a ground skill lands; 0 for an action without such a point.</param>
/// <param name="OnTile">Whether the action is done to a tile, not to what the player carries (ADR-135).</param>
/// <param name="Mends">Whether the hammer mends something worn, which is two quick strokes.</param>
public readonly record struct ActionState(
    ActionAnimationKind Kind,
    float DurationSeconds,
    float RemainingSeconds,
    Vector2 AimDirection,
    uint EquippedItemId,
    byte ComboStep,
    float ImpactDistance = 0f,
    bool OnTile = false,
    bool Mends = false)
{
    /// <summary>Gets an empty idle action state.</summary>
    public static ActionState None { get; } = new(ActionAnimationKind.None, 0f, 0f, Vector2.UnitY, 0, 0);

    /// <summary>Gets normalized [0..1] progress across the current action.</summary>
    public float Progress => this.DurationSeconds <= 0.0001f || this.RemainingSeconds <= 0f
        ? 1f
        : System.Math.Clamp(1f - (this.RemainingSeconds / this.DurationSeconds), 0f, 1f);

    /// <summary>Gets whether the action animation is currently active.</summary>
    public bool IsActive => this.Kind != ActionAnimationKind.None && this.RemainingSeconds > 0f;
}
