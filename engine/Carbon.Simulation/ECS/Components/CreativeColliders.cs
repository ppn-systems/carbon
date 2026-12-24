// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Simulation.ECS.Components;

/// <summary>
/// Constants and collider helpers for Creative Mode flight / terrain &amp; entity no-clip (ADR-078).
/// </summary>
public static class CreativeColliders
{
    /// <summary>Base flight speed multiplier applied over <c>MovementSystem.SprintSpeed</c>.</summary>
    public const float FlightSpeedMultiplier = 1.45f;

    /// <summary>Sprint flight speed multiplier applied over <c>MovementSystem.SprintSpeed</c>.</summary>
    public const float FlightSprintMultiplier = 1.85f;

    /// <summary>Constant visual elevation height in world pixels while flying in Creative Mode.</summary>
    public const float FlightVisualHeight = 14f;

    /// <summary>Returns a no-clip collider that bypasses all terrain, prop, structure, and entity solid collisions.</summary>
    public static Collider2D AsNoClip(Collider2D collider) => collider with { Mask = 0U };
}
