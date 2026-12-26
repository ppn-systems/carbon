// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Combat.Attacks;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// What the server tells a client at the start of an attack: the attack run in a world of its own, so a sheet shows the
/// zone the game would draw and not numbers of its own.
/// </summary>
internal sealed class AnnouncedBlow : IAttackEffects
{
    private const float Dt = 1f / FixedTickClock.WorldTickRate;

    public static AttackPhaseChangedEvent Of(in AttackProfile profile)
    {
        WorldSimulation world = new(FixedTickClock.WorldTickRate);
        AttackSystem attacks = new([profile], new AnnouncedBlow());
        world.RegisterSystem(attacks);
        Entity attacker = world.SpawnEntity(Vector2.Zero, radius: 8f);
        world.Entities.SetVelocity(attacker, new Velocity2D(Vector2.Zero));
        AttackOrder order = new(0, Entity.Null, 1f, 1u, Accuracy: 0f) { Point = new Vector2(60f, 0f) };
        _ = attacks.TryBeginAttack(world, attacker, in order, new FixedTickArgs(0, Dt, 0d));
        return world.Events.Read<AttackPhaseChangedEvent>()[0];
    }

    public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float damage) => false;

    public Entity LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request) => Entity.Null;
}
