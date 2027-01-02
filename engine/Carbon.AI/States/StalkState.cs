// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.AI.Threat;

namespace Carbon.AI.States;

/// <summary>
/// <see cref="AiState.Stalk"/> (ADR-231 D3, D4): keeps its distance, stops when the target stops and goes on when it goes
/// on, and never steps into a light that stands. While an attack runs it leaves the body to the attack.
/// </summary>
internal sealed class StalkState : IAiState
{
    // Nearer than the kept distance by this much it backs away; farther by this much it follows a target that walks.
    private const float Slack = 20f;

    // A target that stands in sight is not crept up on unless it is this much farther than the kept distance.
    private const float StillSlack = 112f;

    // Slower than this a target stands.
    private const float StillSpeedSquared = 16f;

    // How far ahead it looks for light before it steps.
    private const float LightProbe = 18f;

    // Running away is faster than following.
    private const float LeavingPace = 1.6f;

    private readonly ChaseSteering _steering;
    private readonly AiLocomotion _locomotion;

    public StalkState(ChaseSteering steering, AiLocomotion locomotion)
    {
        _steering = steering;
        _locomotion = locomotion;
    }

    /// <summary>Gets or sets the light it keeps out of; none where nobody judges it.</summary>
    public IStalkLight? Light { get; set; }

    public void Step(in AiStepContext context, ref AiBrainComponent brain)
    {
        if (context.IsWindingUp)
        {
            return;
        }

        if (!context.Entities.TryGetComponent(context.Entity, out StalkComponent stalk) ||
            !AiTargetSelector.IsValidLivingTarget(context.Entities, stalk.Target))
        {
            AiLocomotion.Stop(context.World, context.Entity);
            return;
        }

        Vector2 position = context.Position;
        Vector2 target = context.Entities.GetTransform(stalk.Target).Position;
        bool sees = AiSight.HasLineOfSight(context.World, position, target);
        float unseen = sees ? 0f : stalk.UnseenSeconds + context.DeltaTime;
        context.Entities.SetComponent(context.Entity, stalk with { UnseenSeconds = unseen });

        Vector2 offset = position - target;
        float distance = offset.Length();
        Vector2 away = distance > 1e-3f ? offset / distance : Vector2.UnitX;
        float speed = brain.MoveSpeed * AiLocomotion.GroundSpeed(in context) * context.StatusSpeedScale;
        bool standsStill = !context.Entities.HasVelocity(stalk.Target) ||
            context.Entities.GetVelocity(stalk.Target).Linear.LengthSquared() < StillSpeedSquared;

        Vector2 direction;
        if (stalk.IsLeaving)
        {
            direction = away;
            speed *= LeavingPace;
        }
        else if (sees && distance < stalk.KeepDistance - Slack)
        {
            direction = away;
        }
        else if (!sees || distance > stalk.KeepDistance + (standsStill ? StillSlack : Slack))
        {
            // Out of sight it comes on until it sees the target again; light still turns it aside.
            bool clear = WayClearance.HasNavigationClearance(context.World, in context.Terrain, position, target, context.EntityRadius);
            direction = _steering.Direction(in context, target, clear, ref brain);
        }
        else
        {
            direction = Vector2.Zero;
        }

        if (direction != Vector2.Zero)
        {
            direction = this.OutOfLight(in context, direction);
        }

        _locomotion.Walk(in context, direction * speed);
    }

    // The way it wants, or a way beside it that stays dark; nowhere when every one is lit. One that already stands in light
    // (a fire was set down beside it) walks on, so that it gets out.
    private Vector2 OutOfLight(in AiStepContext context, Vector2 direction)
    {
        if (this.Light is not { } light || light.IsLit(context.Position) || !light.IsLit(context.Position + (direction * LightProbe)))
        {
            return direction;
        }

        Vector2 left = new(-direction.Y, direction.X);
        if (!light.IsLit(context.Position + (left * LightProbe)))
        {
            return left;
        }

        return !light.IsLit(context.Position - (left * LightProbe)) ? -left : Vector2.Zero;
    }
}
