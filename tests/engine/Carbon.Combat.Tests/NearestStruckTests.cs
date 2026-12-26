// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Combat.Attacks;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

/// <summary>When more stand in the area than an attack can strike, the nearest to its middle are struck (prompt 327).</summary>
public sealed class NearestStruckTests : IAttackEffects
{
    private const uint VictimLayer = 2;
    private const float Radius = 200f;

    private readonly List<Entity> _struck = [];

    [Theory]
    [InlineData("circle", 20, "outward")]
    [InlineData("circle", 20, "inward")]
    [InlineData("circle", 20, "mixed")]
    [InlineData("circle", 40, "outward")]
    [InlineData("circle", 40, "inward")]
    [InlineData("circle", 40, "mixed")]
    [InlineData("arc", 20, "outward")]
    [InlineData("arc", 20, "inward")]
    [InlineData("arc", 20, "mixed")]
    [InlineData("arc", 40, "outward")]
    [InlineData("arc", 40, "inward")]
    [InlineData("arc", 40, "mixed")]
    public void The_nearest_sixteen_are_struck(string shape, int standing, string added)
    {
        WorldSimulation world = new(tickRate: 20);
        Entity attacker = world.SpawnEntity(Vector2.Zero, radius: 6f);
        IEnumerable<int> order = Enumerable.Range(0, standing);
        order = added switch
        {
            "inward" => order.Reverse(),
            "mixed" => order.OrderBy(i => i * 17 % standing),
            _ => order,
        };
        Dictionary<int, Entity> at = order.ToDictionary(i => i, i => Stand(world, i));

        _ = this.Strike(world, attacker, shape);

        _struck.Should().BeEquivalentTo(Enumerable.Range(0, AttackHitList.Capacity).Select(i => at[i]));
    }

    [Theory]
    [InlineData("circle")]
    [InlineData("arc")]
    public void With_no_more_than_there_is_room_for_the_order_is_the_grids(string shape)
    {
        WorldSimulation world = new(tickRate: 20);
        Entity attacker = world.SpawnEntity(Vector2.Zero, radius: 6f);
        for (int i = AttackHitList.Capacity - 1; i >= 0; i--)
        {
            _ = Stand(world, i);
        }

        Span<Entity> found = stackalloc Entity[32];
        world.Overlaps.Circle(Vector2.Zero, Radius, found, out int count, VictimLayer);

        _ = this.Strike(world, attacker, shape);

        _struck.Should().Equal(found[..count].ToArray());
    }

    [Theory]
    [InlineData("circle")]
    [InlineData("arc")]
    public void The_nearest_of_those_not_struck_yet_take_the_room_that_is_left(string shape)
    {
        WorldSimulation world = new(tickRate: 20);
        Entity attacker = world.SpawnEntity(Vector2.Zero, radius: 6f);
        Entity[] at = [.. Enumerable.Range(0, 40).Reverse().Select(i => Stand(world, i)).Reverse()];
        AttackHitList hits = at.Take(10).Aggregate(default(AttackHitList), (list, entity) => list.With(entity));

        _ = this.Strike(world, attacker, shape, hits);

        _struck.Should().BeEquivalentTo(at.Skip(10).Take(AttackHitList.Capacity - 10));
    }

    [Fact]
    public void Two_at_the_same_distance_go_by_entity()
    {
        WorldSimulation world = new(tickRate: 20);
        Entity attacker = world.SpawnEntity(Vector2.Zero, radius: 6f);
        Entity[] at = [.. Enumerable.Range(0, 20).Select(_ => Stand(world, 3))];

        _ = this.Strike(world, attacker, "circle");

        _struck.Should().BeEquivalentTo(at.OrderBy(e => e.Id).Take(AttackHitList.Capacity));
    }

    [Fact]
    public void Choosing_among_a_crowd_allocates_nothing()
    {
        WorldSimulation world = new(tickRate: 20);
        Entity attacker = world.SpawnEntity(Vector2.Zero, radius: 6f);
        for (int i = 0; i < 40; i++)
        {
            _ = Stand(world, i);
        }

        AttackStrikes strikes = new(this);
        AttackStateComponent state = default(AttackStateComponent) with { Direction = Vector2.UnitX, TargetLayerMask = VictimLayer };
        _struck.Capacity = AttackHitList.Capacity;

        AllocationResult result = AllocationProbe.Measure(100, 100, call =>
        {
            _struck.Clear();
            AttackStateComponent fresh = state with { Hits = default };
            _ = strikes.Arc(world, attacker, in fresh, Vector2.Zero, Radius, 1f);
        });

        result.Bytes.Should().Be(0L, result.ToString());
    }

    bool IAttackEffects.ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float damage)
    {
        _struck.Add(victim);
        return true;
    }

    void IAttackEffects.LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request)
    {
    }

    // The i-th from the middle, ahead of the attacker.
    private static Entity Stand(WorldSimulation world, int i)
    {
        Entity victim = world.SpawnEntity(new Vector2(20f + (i * 4f), (i % 5) - 2f), radius: 5f);
        world.Entities.SetCollider(victim, Collider2D.CreateCircle(5f) with { Layer = VictimLayer });
        return victim;
    }

    private AttackStateComponent Strike(WorldSimulation world, Entity attacker, string shape, AttackHitList hits = default)
    {
        AttackStrikes strikes = new(this);
        AttackStateComponent state = default(AttackStateComponent) with
        {
            Direction = Vector2.UnitX,
            Damage = 1f,
            TargetLayerMask = VictimLayer,
            Hits = hits
        };
        return shape == "arc"
            ? strikes.Arc(world, attacker, in state, Vector2.Zero, Radius, 1f)
            : strikes.Circle(world, attacker, in state, Vector2.Zero, Radius);
    }
}
