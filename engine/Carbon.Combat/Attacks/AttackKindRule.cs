// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Combat.Attacks;

/// <summary>How one <see cref="AttackKind"/> is carried out. Holds nothing about any single attack.</summary>
internal abstract class AttackKindRule
{
    /// <summary>Gets whether the attack still follows its target on the given tick of its wind-up.</summary>
    public virtual bool Follows(in AttackProfile profile, uint windupTick) => false;

    /// <summary>Gets whether <paramref name="windupTick"/> lies in the first <paramref name="tenths"/> tenths of the wind-up.</summary>
    protected static bool FollowsFor(in AttackProfile profile, uint windupTick, uint tenths) =>
        profile.WindupTicks <= 1U || windupTick * 10U <= profile.WindupTicks * tenths;

    /// <summary>Gets how many seconds of the target's movement the aim is ahead of it, for a perfect attacker.</summary>
    public abstract float LeadSeconds(in AttackProfile profile, float distance, float secondsLeft);

    /// <summary>Gets how the attacker moves on a wind-up tick on which the attack follows its target.</summary>
    public virtual Vector2 WindupVelocity(in AttackStateComponent state, in AttackProfile profile) => Vector2.Zero;

    /// <summary>Gets how the attacker moves during the travel phase, which lasts <paramref name="seconds"/>.</summary>
    public virtual Vector2 TravelVelocity(in AttackStateComponent state, in AttackProfile profile, float seconds) => Vector2.Zero;

    /// <summary>Gets the area the attack warns of and strikes.</summary>
    public virtual AttackAreaShape AreaShape(in AttackProfile profile) => profile.Shape;

    /// <summary>Gets how far to each side of its aim the attack reaches, in radians.</summary>
    public virtual float HalfAngle(in AttackProfile profile) => profile.HalfAngleRadians;

    /// <summary>Carries out one active tick and returns the state with whom it struck.</summary>
    public abstract AttackStateComponent Strike(
        WorldSimulation world,
        Entity attacker,
        in AttackStateComponent state,
        in AttackProfile profile,
        float deltaTime);
}
