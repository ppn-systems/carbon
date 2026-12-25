// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Primitives.Math;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;

namespace Carbon.Simulation.World;

/// <summary>
/// Where every entity was when the running tick started, and what lies between that and where it is now, for drawing
/// frames between two ticks.
/// </summary>
public sealed class TransformHistory
{
    private readonly EntityRegistry _entities;
    private readonly FixedTickClock _clock;

    internal TransformHistory(EntityRegistry entities, FixedTickClock clock)
    {
        _entities = entities;
        _clock = clock;
    }

    /// <summary>
    /// Computes the smoothly interpolated transform of an entity between its previous and current fixed ticks.
    /// </summary>
    /// <param name="entity">Target entity handle.</param>
    /// <param name="alpha">Optional interpolation fraction [0..1]; defaults to <see cref="FixedTickClock.InterpolationAlpha"/>.</param>
    /// <returns>The interpolated <see cref="Transform2D"/>.</returns>
    public Transform2D GetInterpolatedTransform(Entity entity, float? alpha = null)
    {
        ref readonly Transform2D current = ref _entities.GetTransform(entity);
        if (!_entities.HasPreviousTransform(entity))
        {
            return current;
        }

        float t = Math.Clamp(alpha ?? _clock.InterpolationAlpha, 0f, 1f);
        ref readonly PreviousTransform2D previous = ref _entities.GetPreviousTransform(entity);
        Vector2 pos = Vector2.Lerp(previous.Position, current.Position, t);
        float deltaRot = DeterministicMath.WrapAngle(current.Rotation - previous.Rotation);
        float rot = DeterministicMath.WrapAngle(previous.Rotation + (deltaRot * t));
        return new Transform2D(pos, rot);
    }

    /// <summary>
    /// Computes the smoothly interpolated world position of an entity between its previous and current fixed ticks.
    /// </summary>
    /// <param name="entity">Target entity handle.</param>
    /// <param name="alpha">Optional interpolation fraction [0..1]; defaults to <see cref="FixedTickClock.InterpolationAlpha"/>.</param>
    /// <returns>The interpolated 2D world position.</returns>
    public Vector2 GetInterpolatedPosition(Entity entity, float? alpha = null) =>
        this.GetInterpolatedTransform(entity, alpha).Position;

    /// <summary>
    /// Computes the smoothly interpolated vertical jump height offset of an entity between fixed ticks.
    /// </summary>
    public float GetInterpolatedJumpHeight(Entity entity, float? alpha = null)
    {
        if (!_entities.HasComponent<JumpComponent>(entity))
        {
            return 0f;
        }

        ref readonly JumpComponent jump = ref _entities.GetComponent<JumpComponent>(entity);
        float t = Math.Clamp(alpha ?? _clock.InterpolationAlpha, 0f, 1f);
        if (jump.IsAirborne && jump.DurationSeconds > 0f)
        {
            float interpElapsed = jump.PreviousElapsedSeconds + ((jump.ElapsedSeconds - jump.PreviousElapsedSeconds) * t);
            return JumpSystem.EvaluateArcHeight(interpElapsed / jump.DurationSeconds, jump.PeakHeight);
        }

        // Settle landing smoothly or hold sustained vertical elevation (Creative flight).
        return (jump.PreviousVisualHeight > 0f || jump.VisualHeight > 0f)
            ? MathF.Max(0f, jump.PreviousVisualHeight + ((jump.VisualHeight - jump.PreviousVisualHeight) * t))
            : 0f;
    }

    // Run first in a tick, before anything moves or teleports.
    internal void Capture()
    {
        ComponentPool<Transform2D> transforms = _entities.GetPool<Transform2D>();
        ComponentPool<PreviousTransform2D> previous = _entities.GetPool<PreviousTransform2D>();
        ReadOnlySpan<int> slots = transforms.EntitySlots;
        Span<Transform2D> values = transforms.AsSpan();

        for (int i = 0; i < slots.Length; i++)
        {
            int slot = slots[i];
            if (previous.Has(slot))
            {
                ref PreviousTransform2D prev = ref previous.Get(slot);
                Vector2 pos = values[i].Position;
                float rot = values[i].Rotation;
                if (prev.Position != pos || prev.Rotation != rot)
                {
                    prev = new PreviousTransform2D(pos, rot);
                }

                continue;
            }

            Entity entity = _entities.GetEntity(slot);
            if (entity.IsValid)
            {
                _entities.SetPreviousTransform(entity, new PreviousTransform2D(values[i].Position, values[i].Rotation));
            }
        }
    }
}
