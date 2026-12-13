// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;

namespace Carbon.Simulation.ECS.Systems;

/// <summary>
/// Starts and advances vertical jump arcs across active entities, clearing <see cref="TerrainMask.Grounded"/> on
/// their collider while airborne so they can traverse single-step cliff height transitions cleanly.
/// </summary>
public static class JumpSystem
{
    /// <summary>Default jump airtime in seconds (~14 ticks at 30 Hz, clearing > 3 tiles at base walk speed).</summary>
    public const float DefaultDurationSeconds = 0.46f;

    /// <summary>Default parabolic arc peak height in world pixels.</summary>
    public const float DefaultPeakHeight = 26f;

    /// <summary>Brief recovery buffer after landing before the next jump can start.</summary>
    public const float DefaultCooldownSeconds = 0.12f;

    /// <summary>
    /// Attempts to start a jump on <paramref name="entity"/> if it is alive, grounded, and off cooldown.
    /// </summary>
    public static bool TryStartJump(
        EntityRegistry entities,
        Entity entity,
        float durationSeconds = DefaultDurationSeconds,
        float peakHeight = DefaultPeakHeight,
        float cooldownSeconds = DefaultCooldownSeconds)
    {
        ArgumentNullException.ThrowIfNull(entities);
        if (!entities.IsAlive(entity))
        {
            return false;
        }

        JumpComponent jump = entities.TryGetComponent(entity, out JumpComponent existing) ? existing : default;
        bool hasCollider = entities.HasCollider(entity);
        Collider2D collider = hasCollider ? entities.GetCollider(entity) : default;
        if (!TryStartJump(ref jump, ref collider, hasCollider, durationSeconds, peakHeight, cooldownSeconds))
        {
            return false;
        }

        SetJumpState(entities, entity, in jump);
        if (hasCollider)
        {
            entities.GetCollider(entity) = collider;
        }

        return true;
    }

    /// <summary>
    /// Attempts to start a jump in-place on <paramref name="jump"/> and its <paramref name="collider"/>.
    /// Shared by live simulation and <c>PredictionReconciler</c>.
    /// </summary>
    public static bool TryStartJump(
        ref JumpComponent jump,
        ref Collider2D collider,
        bool hasCollider,
        float durationSeconds = DefaultDurationSeconds,
        float peakHeight = DefaultPeakHeight,
        float cooldownSeconds = DefaultCooldownSeconds)
    {
        if (jump.IsAirborne || jump.CooldownRemaining > 0f)
        {
            return false;
        }

        jump.PreviousElapsedSeconds = 0f;
        jump.ElapsedSeconds = 0f;
        jump.DurationSeconds = durationSeconds;
        jump.PeakHeight = peakHeight;
        jump.CooldownRemaining = cooldownSeconds;
        jump.PreviousVisualHeight = 0f;
        jump.VisualHeight = 0f;
        if (hasCollider)
        {
            collider = collider with { Mask = collider.Mask & ~TerrainMask.Grounded };
        }

        return true;
    }

    /// <summary>
    /// Advances active jump arcs and cooldowns across all entities in <paramref name="entities"/>.
    /// </summary>
    public static void Update(
        EntityRegistry entities,
        float dt,
        Action<Entity, EntityDirtyMask>? markDirty)
    {
        ArgumentNullException.ThrowIfNull(entities);
        if (dt <= 0f)
        {
            return;
        }

        ComponentPool<JumpComponent> jumps = entities.GetPool<JumpComponent>();
        ComponentPool<Collider2D> colliders = entities.GetPool<Collider2D>();
        ReadOnlySpan<int> slots = jumps.EntitySlots;
        Span<JumpComponent> jumpSpan = jumps.AsSpan();

        for (int i = 0; i < slots.Length; i++)
        {
            int slot = slots[i];
            Entity entity = entities.GetEntity(slot);
            if (!entity.IsValid)
            {
                continue;
            }

            ref JumpComponent jump = ref jumpSpan[i];
            bool hasCollider = colliders.Has(slot);
            Collider2D col = hasCollider ? colliders.Get(slot) : default;
            if (StepSingle(ref jump, ref col, hasCollider, dt))
            {
                if (hasCollider)
                {
                    colliders.Get(slot) = col;
                }

                markDirty?.Invoke(entity, EntityDirtyMask.Transform);
            }
            else if (hasCollider)
            {
                colliders.Get(slot) = col;
            }
        }
    }

    /// <summary>
    /// Evaluates the vertical jump offset above ground for normalized airtime <paramref name="normalizedTime"/> (<c>[0..1]</c>).
    /// Uses a brisk launch and floaty apex curve (<c>sin(pi * t)^0.78</c>) so rises feel snappy and crests stay readable.
    /// </summary>
    public static float EvaluateArcHeight(float normalizedTime, float peakHeight)
    {
        if (peakHeight <= 0f)
        {
            return 0f;
        }

        float clamped = Math.Clamp(normalizedTime, 0f, 1f);
        if (clamped <= 0f || clamped >= 1f)
        {
            return 0f;
        }

        return peakHeight * MathF.Pow(MathF.Sin(clamped * MathF.PI), 0.78f);
    }

    /// <summary>
    /// Advances a single <see cref="JumpComponent"/> by <paramref name="dt"/>, updating <paramref name="collider"/>
    /// and returning <see langword="true"/> while airborne or on the landing tick.
    /// </summary>
    public static bool StepSingle(
        ref JumpComponent jump,
        ref Collider2D collider,
        bool hasCollider,
        float dt)
    {
        jump.PreviousElapsedSeconds = jump.ElapsedSeconds;
        jump.PreviousVisualHeight = jump.VisualHeight;

        if (!jump.IsAirborne)
        {
            if (jump.CooldownRemaining > 0f)
            {
                jump.CooldownRemaining = MathF.Max(0f, jump.CooldownRemaining - dt);
            }

            if (hasCollider && collider.Mask != 0U && TerrainMask.IsJumping(collider.Mask))
            {
                collider = collider with { Mask = collider.Mask | TerrainMask.Grounded };
            }

            return false;
        }

        jump.ElapsedSeconds += dt;
        if (jump.ElapsedSeconds >= jump.DurationSeconds)
        {
            jump.ElapsedSeconds = 0f;
            jump.DurationSeconds = 0f;
            jump.VisualHeight = 0f;
            if (hasCollider && collider.Mask != 0U && TerrainMask.IsJumping(collider.Mask))
            {
                collider = collider with { Mask = collider.Mask | TerrainMask.Grounded };
            }

            return true;
        }

        float t = Math.Clamp(jump.ElapsedSeconds / jump.DurationSeconds, 0f, 1f);
        jump.VisualHeight = EvaluateArcHeight(t, jump.PeakHeight);
        if (hasCollider && !TerrainMask.IsJumping(collider.Mask))
        {
            collider = collider with { Mask = collider.Mask & ~TerrainMask.Grounded };
        }

        return true;
    }

    private static void SetJumpState(EntityRegistry entities, Entity entity, in JumpComponent jump) =>
        entities.SetComponent(entity, in jump);
}
