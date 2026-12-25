// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS.Systems;

namespace Carbon.Simulation.Movement;

/// <summary>
/// What one move input does to a mover, on the server's tick and in the client's replay of it (ADR-049, ADR-078,
/// ADR-094): a mover that nothing is solid to neither jumps nor feels terrain; otherwise it starts the jump asked for,
/// and takes the speed of the ground, or of the boat where one floats.
/// </summary>
public static class MoveInputRule
{
    /// <summary>Applies one input to a mover.</summary>
    /// <param name="intent">What the mover is told to do.</param>
    /// <param name="position">Where the mover is, to sample the terrain.</param>
    /// <param name="drag">Linear damping; when positive, no direction leaves the velocity to decay.</param>
    /// <param name="physics">World physics; <see langword="null"/> when there is no terrain to feel.</param>
    /// <param name="mover">The mover, changed in place.</param>
    /// <returns>What changed.</returns>
    public static MoveInputEffect Apply(in MoveIntent intent, Vector2 position, float drag, IWorldPhysics2D? physics, ref MoverState mover)
    {
        bool noClip = mover.HasCollider && mover.Collider.IsNoClip;
        bool jumped = intent.Jump && !noClip && JumpSystem.TryStartJump(ref mover.Jump, ref mover.Collider, mover.HasCollider);
        IWorldPhysics2D? felt = noClip ? null : physics;
        bool steered = MovementSystem.ApplyMoveInput(intent.Direction, intent.Speed, position, drag, felt, ref mover.Velocity, intent.HullSpeed);
        if (steered)
        {
            mover.Afloat = MovementSystem.IsAfloat(intent.HullSpeed, position, felt);
        }

        return new MoveInputEffect(jumped, steered);
    }
}
