// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Items.Rift;
using Carbon.Maps.Rift;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>What the drawn rules of a rift do to one member in one tick, and in which order (ADR-106 D5).</summary>
public sealed class RiftRuleOrderTests
{
    private const float Heal = 30f;
    private const float Plenty = 10_000f;

    [Fact]
    public async Task HealingIsWitheredBeforeABlastLands()
    {
        using RiftWorldFixture f = new();
        Hero[] party = await RunningAsync(f, RiftModifier.Withering, RiftModifier.Volatile);
        Hero hero = party[0];
        float max = f.Health(hero).Max;
        f.SetHealth(hero, max / 2f);
        f.Step(1);
        float before = f.Health(hero).Current;

        (Entity entity, ulong networkId, _, _) = f.Monsters()[0];
        f.SimulationOf(hero).Entities.SetTransform(entity, f.SimulationOf(hero).Entities.GetTransform(entity) with { Position = f.Position(hero) });
        f.Rift.HitPay.Pay(f.State(hero), networkId, 1000f, true);
        f.Rift.Deaths.Die(entity);
        f.RemoveMonsters();
        f.SetHealth(hero, before + Heal);
        f.Step(1);

        float expected = before + (Heal * RiftRules.WitheredHealing) - (max * RiftRules.ExplosionShare);
        f.Health(hero).Current.Should().BeApproximately(expected, 0.01f);
    }

    [Fact]
    public async Task HealingIsWitheredBeforeAPoolHurts()
    {
        using RiftWorldFixture f = new();
        Hero[] party = await RunningAsync(f, RiftModifier.Withering, RiftModifier.ToxicFloor);
        Hero hero = party[0];
        List<float> changes = InPoolForASecond(f, hero, Heal);

        float kept = Heal * RiftRules.WitheredHealing;
        changes.Should().ContainSingle(c => Near(c, kept - (Plenty * RiftRules.PoolShare)));
        changes.FindAll(c => Near(c, kept)).Should().HaveCount(changes.Count - 1);
    }

    [Fact]
    public async Task ABlastAndAPool_BothHurtInOneTick()
    {
        using RiftWorldFixture f = new();
        Hero[] party = await RunningAsync(f, RiftModifier.Volatile, RiftModifier.ToxicFloor);
        Hero hero = party[0];
        foreach ((Entity other, _, _, _) in f.Monsters().Skip(1))
        {
            f.SimulationOf(hero).DespawnEntity(other);
        }

        // Up to the tick before a full second, the one in which the pool hurts.
        while ((WorldProbe.Clock(f.Rift).CurrentTick + 1UL) % RiftWorldFixture.TickRate != 0UL)
        {
            f.Step(1);
        }

        (Entity entity, ulong networkId, _, _) = f.Monsters()[0];
        Vector2 pool = Pool(f);
        f.Move(hero, pool);
        f.SimulationOf(hero).Entities.SetTransform(entity, f.SimulationOf(hero).Entities.GetTransform(entity) with { Position = pool });
        f.Rift.HitPay.Pay(f.State(hero), networkId, 1000f, true);
        f.Rift.Deaths.Die(entity);
        Give(f, hero, Plenty / 2f);
        f.Step(1);

        float expected = (Plenty / 2f) - (Plenty * RiftRules.ExplosionShare) - (Plenty * RiftRules.PoolShare);
        f.Health(hero).Current.Should().BeApproximately(expected, 0.01f);
    }

    [Fact]
    public async Task TheSameKey_DrawsTheSameTwoRules()
    {
        (RiftModifier First, RiftModifier Second) one = await DrawAsync();
        (RiftModifier First, RiftModifier Second) again = await DrawAsync();

        again.Should().Be(one);
        one.First.Should().NotBe(one.Second);
        one.Should().Be((RiftModifier.ToxicFloor, RiftModifier.Bodyguards), "this key drew these before the split");
    }

    private static async Task<(RiftModifier, RiftModifier)> DrawAsync()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        RiftStatusSnapshot offer = await f.SendAsync(party[0], WorldAsks.Rift.Open, 1).ConfigureAwait(false);
        offer.Error.Should().Be(RiftError.None);
        return (offer.FirstModifier, offer.SecondModifier);
    }

    private static async Task<Hero[]> RunningAsync(RiftWorldFixture f, RiftModifier first, RiftModifier second)
    {
        Hero[] party = f.Party("An", "Binh");
        f.Force(party, first, second);
        await f.StartAsync(party).ConfigureAwait(false);
        return party;
    }

    private static Vector2 Pool(RiftWorldFixture f)
    {
        (int x, int y) = RiftArenaLayout.GetOrigin(0, 0);
        (float px, float py) = RiftArenaLayout.GetPoolOffset(2);
        return new Vector2((x + px) * f.Rift.TileSize, (y + py) * f.Rift.TileSize);
    }

    // Holds the hero in a pool of the first, emptied room for the second in which every pool hurts once, healed before
    // each tick. Returns what each tick changed, from the health the tick before left.
    private static List<float> InPoolForASecond(RiftWorldFixture f, Hero hero, float heal)
    {
        f.RemoveMonsters();
        Vector2 pool = Pool(f);
        Give(f, hero, Plenty / 2f);
        f.Move(hero, pool);
        f.Step(1);

        List<float> changes = [];
        for (int tick = 0; tick < RiftWorldFixture.TickRate; tick++)
        {
            float left = f.Health(hero).Current;
            Give(f, hero, left + heal);
            f.Move(hero, pool);
            f.Step(1);
            changes.Add(f.Health(hero).Current - left);
        }

        return changes;
    }

    // Health so large that a second of pools and blasts neither fills nor empties it.
    private static void Give(RiftWorldFixture f, Hero hero, float current) =>
        f.SimulationOf(hero).Entities.SetHealth(f.State(hero).Entity, new HealthComponent(current, Plenty));

    private static bool Near(float value, float expected) => value > expected - 0.01f && value < expected + 0.01f;
}
