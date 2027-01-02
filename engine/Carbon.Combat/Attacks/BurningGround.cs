// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Hitboxes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Combat.Attacks;

/// <summary>
/// The ground a spell left burning: whoever of its targets stands in a patch is struck again at every pulse until it burns
/// out, or its maker is gone. The patches are held in a fixed table, so a step allocates nothing.
/// </summary>
internal sealed class BurningGround(IAttackEffects effects)
{
    /// <summary>The patches held at once. A further one takes the place of the one nearest its end.</summary>
    public const int Capacity = 64;

    private readonly Patch[] _patches = new Patch[Capacity];
    private int _count;

    public int Count => _count;

    /// <summary>Sets a circle alight where the spell of <paramref name="attacker"/> has just struck.</summary>
    public void Light(Entity attacker, Vector2 centre, float damage, uint targetLayerMask, in AttackProfile profile)
    {
        int at = _count;
        if (at == Capacity)
        {
            at = 0;
            for (int i = 1; i < Capacity; i++)
            {
                at = _patches[i].TicksLeft < _patches[at].TicksLeft ? i : at;
            }
        }
        else
        {
            _count++;
        }

        _patches[at] = new Patch(
            attacker, centre, profile.AreaRadius, damage * profile.LingerDamageMultiplier, targetLayerMask,
            profile.LingerTicks, profile.LingerPulseTicks, Age: 0);
    }

    public void Step(WorldSimulation world)
    {
        // From the end, so that a patch that goes out is replaced by one already stepped.
        for (int i = _count - 1; i >= 0; i--)
        {
            Patch patch = _patches[i];
            if (!world.Entities.IsAlive(patch.Attacker))
            {
                this.Remove(i);
                continue;
            }

            patch = patch with { TicksLeft = patch.TicksLeft - 1, Age = patch.Age + 1 };
            _patches[i] = patch;
            if (patch.Age % patch.PulseTicks == 0)
            {
                this.Pulse(world, in patch);
            }

            if (patch.TicksLeft == 0)
            {
                this.Remove(i);
            }
        }
    }

    private void Remove(int at) => _patches[at] = _patches[--_count];

    private void Pulse(WorldSimulation world, in Patch patch)
    {
        Span<Entity> victims = stackalloc Entity[HitboxQuery.MaxResults];
        world.Overlaps.Circle(patch.Centre, patch.Radius, victims, out int count, patch.TargetLayerMask);
        for (int v = 0; v < count && world.Entities.IsAlive(patch.Attacker); v++)
        {
            if (victims[v] != patch.Attacker)
            {
                _ = effects.ApplyHit(world, patch.Attacker, victims[v], patch.Centre, patch.Damage);
            }
        }
    }

    private readonly record struct Patch(
        Entity Attacker,
        Vector2 Centre,
        float Radius,
        float Damage,
        uint TargetLayerMask,
        uint TicksLeft,
        uint PulseTicks,
        uint Age);
}
