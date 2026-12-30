// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Combat.Attacks;
using Carbon.Physics.Obstacles;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Skills;

/// <summary>
/// Where a cast goes: from where, which way and onto which spot. A dash also carries the caster there. Called only under
/// the world lock.
/// </summary>
internal sealed class SkillAim(WorldSimulation simulation, IWorldPhysics2D physics)
{
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    private readonly IWorldPhysics2D _physics = physics ?? throw new ArgumentNullException(nameof(physics));

    public SkillShot Land(PlayerState state, SkillDefinition skill, in SkillSpec spec)
    {
        Vector2 origin = _simulation.Entities.GetTransform(state.Entity).Position;
        Vector2 direction = AimDirection.Of(origin, state.PendingAttackAim);
        Vector2 center = origin;
        if (skill.EffectKind == SkillEffectKind.GroundNova)
        {
            float clicked = (state.PendingAttackAim - origin).Length();
            float distance = MathF.Min(clicked, spec.CastRange > 0f ? spec.CastRange : 200f);
            center = AimLanding.GroundPoint(_physics, origin, direction, distance);
        }
        else if (skill.EffectKind == SkillEffectKind.DashStrike)
        {
            float distance = spec.CastRange > 0f ? spec.CastRange : 80f;
            uint terrain = _simulation.Entities.HasCollider(state.Entity) ? _simulation.Entities.GetCollider(state.Entity).Mask : uint.MaxValue;
            center = AimLanding.Dash(_physics, origin, direction, distance, terrain);
            Transform2D standing = _simulation.Entities.GetTransform(state.Entity);
            _simulation.Entities.SetTransform(state.Entity, standing with { Position = center });
            _simulation.MarkDirty(state.Entity, EntityDirtyMask.Transform);
        }

        return new SkillShot(origin, direction, center);
    }
}
