// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Systems;
using Carbon.AI.Threat;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.AI.Tests;

/// <summary>ADR-112: an actor nobody is near thinks every fourth tick, and nothing else does.</summary>
public sealed class AiThinkingRateTests
{
    private const float WatchRadius = 1024f;
    private const int Ticks = 40;
    private const int SlowRuns = Ticks / AiBehaviorSystem.UnwatchedThinkIntervalTicks;
    private static readonly Vector2 s_far = new(5000f, 5000f);

    [Theory]
    [InlineData("unwatched", SlowRuns)]
    [InlineData("watched", Ticks)]
    [InlineData("at the edge", Ticks)]
    [InlineData("not opted in", Ticks)]
    [InlineData("fighting", Ticks)]
    [InlineData("returning", Ticks)]
    [InlineData("marching", Ticks)]
    [InlineData("threatened", Ticks)]
    [InlineData("hurt", Ticks)]
    [InlineData("rate off", Ticks)]
    public void Update_ActorInEachSituation_ThinksAtItsRate(string situation, int expectedRuns)
    {
        Arena arena = new();
        Entity actor = arena.Spawn(s_far);
        switch (situation)
        {
            case "watched":
                arena.Watchers.Add(s_far + new Vector2(200f, 0f));
                break;
            case "at the edge":
                arena.Watchers.Add(s_far + new Vector2(WatchRadius, 0f));
                break;
            case "not opted in":
                arena.Change(actor, brain => brain with { SlowsWhenUnwatched = false });
                break;
            case "fighting":
                Entity prey = arena.World.SpawnEntity(s_far + new Vector2(300f, 0f), 8f);
                arena.World.Entities.SetHealth(prey, new HealthComponent(1000f, 1000f));
                arena.Change(actor, brain => brain with { State = AiState.Chase, TargetEntity = prey });
                break;
            case "returning":
                arena.Change(actor, brain => brain with { State = AiState.ReturnHome, HomePosition = s_far + new Vector2(2000f, 0f) });
                break;
            case "marching":
                arena.Change(actor, brain => brain with { Marches = true });
                break;
            case "threatened":
                Entity attacker = arena.World.SpawnEntity(s_far + new Vector2(300f, 0f), 8f);
                arena.World.Entities.SetHealth(attacker, new HealthComponent(1000f, 1000f));
                arena.World.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(actor, static () => new ThreatTable()).AddThreat(attacker, 5f);
                break;
            case "hurt":
                arena.World.Entities.SetHealth(actor, new HealthComponent(50f, 100f));
                break;
            case "rate off":
                arena.Ai.WatchRadius = 0f;
                break;
            default:
                situation.Should().Be("unwatched", "every other case sets something up");
                break;
        }

        arena.Step(Ticks);

        arena.RunsOf(actor).Should().Be(expectedRuns);
    }

    [Fact]
    public void Update_ManyUnwatchedActors_TakeTurnsByEntityId()
    {
        Arena arena = new();
        Entity[] actors = [.. Enumerable.Range(0, 8).Select(i => arena.Spawn(s_far + new Vector2(i * 64f, 0f)))];

        for (int tick = 0; tick < AiBehaviorSystem.UnwatchedThinkIntervalTicks; tick++)
        {
            int before = arena.TotalRuns;
            arena.Step(1);
            (arena.TotalRuns - before).Should().Be(2, "eight actors with consecutive ids share four ticks");
        }

        actors.Select(arena.RunsOf).Should().AllBeEquivalentTo(1);
    }

    [Theory]
    [InlineData("someone comes near")]
    [InlineData("it is hurt")]
    public void Update_UnwatchedActor_ThinksInTheTickThatChanges(string change)
    {
        Arena arena = new();
        Entity actor = arena.Spawn(s_far);

        // Stop on the tick after its turn, so the next three are ticks it would sit out.
        while (arena.RunsOf(actor) == 0)
        {
            arena.Step(1);
        }

        arena.Step(1);
        arena.RunsOf(actor).Should().Be(1, "it sits this tick out");

        if (change == "it is hurt")
        {
            arena.World.Entities.SetHealth(actor, new HealthComponent(50f, 100f));
        }
        else
        {
            arena.Watchers.Add(s_far + new Vector2(100f, 0f));
        }

        arena.Step(1);

        arena.RunsOf(actor).Should().Be(2);
    }

    [Fact]
    public void Update_UnwatchedActor_CountsTheTicksItSatOut()
    {
        Arena arena = new();
        Entity slow = arena.Spawn(s_far);
        Entity quick = arena.Spawn(s_far + new Vector2(64f, 0f));
        arena.Change(slow, brain => brain with { State = AiState.Patrol, PatrolRadius = 96f, PatrolWaitTicks = 100 });
        arena.Change(quick, brain => brain with { State = AiState.Patrol, PatrolRadius = 96f, PatrolWaitTicks = 100, SlowsWhenUnwatched = false });

        arena.Step(Ticks);

        arena.Brain(slow).PatrolWaitTicks.Should().Be(arena.Brain(quick).PatrolWaitTicks).And.Be(100U - Ticks);
    }

    [Fact]
    public void Update_FastUnwatchedPatroller_ReachesItsWaypointsAndKeepsWalking()
    {
        // 180 units a second at patrol pace walks 14 units between two turns, more than the 4-unit arrival circle.
        Arena arena = new();
        Entity actor = arena.Spawn(s_far);
        arena.Change(actor, brain => brain with { State = AiState.Patrol, PatrolRadius = 96f, MoveSpeed = 180f });
        HashSet<Vector2> waypoints = [];

        for (int i = 0; i < 900; i++)
        {
            arena.Step(1);
            _ = waypoints.Add(arena.Brain(actor).PatrolDestination);
        }

        waypoints.Count.Should().BeGreaterThan(8, "a patroller that passes its waypoint and turns back would keep one for ever");
    }

    [Fact]
    public void Update_TwoEqualWorlds_GiveEqualResults()
    {
        static List<(Vector2 Position, AiBrainComponent Brain)> Run()
        {
            Arena arena = new();
            Entity[] actors = [.. Enumerable.Range(0, 12).Select(i => arena.Spawn(new Vector2(3000f + (i * 400f), 3000f)))];
            foreach (Entity actor in actors)
            {
                arena.Change(actor, brain => brain with { State = AiState.Patrol, PatrolRadius = 96f });
            }

            arena.Watchers.Add(new Vector2(3000f, 3000f));
            arena.Step(300);
            return [.. actors.Select(a => (arena.World.Entities.GetTransform(a).Position, arena.Brain(a)))];
        }

        Run().Should().Equal(Run());
    }

    [Fact]
    public void Update_WatchedAndUnwatchedActors_AllocatesNothing()
    {
        Arena arena = new();
        for (int i = 0; i < 200; i++)
        {
            Entity actor = arena.Spawn(new Vector2(i * 300f, 0f));
            arena.Change(actor, brain => brain with { State = AiState.Patrol, PatrolRadius = 96f });
        }

        for (int i = 0; i < 100; i++)
        {
            arena.Watchers.Add(new Vector2(i * 37f, 0f));
        }

        AllocationResult window = AllocationProbe.Measure(300, warmupIterations: 400, i => arena.Step(1));

        window.BytesPerIteration.Should().Be(0d, $"the tick is a hot path ({window})");
    }

    private sealed class Arena
    {
        private readonly Dictionary<Entity, int> _runs = [];
        private ulong _tick;

        public Arena()
        {
            TestAiBody body = new()
            {
                // Asked once for every actor that thinks.
                SpeedScale = entity =>
                {
                    _runs[entity] = this.RunsOf(entity) + 1;
                    return 1f;
                },
            };
            this.Ai = new AiBehaviorSystem(body) { WatchRadius = WatchRadius };
            this.World.RegisterSystem(this.Ai);
        }

        public WorldSimulation World { get; } = new(tickRate: 30);

        public AiBehaviorSystem Ai { get; }

        public List<Vector2> Watchers { get; } = [];

        public int TotalRuns => _runs.Values.Sum();

        public int RunsOf(Entity entity) => _runs.GetValueOrDefault(entity);

        public AiBrainComponent Brain(Entity entity) => this.World.Entities.GetComponent<AiBrainComponent>(entity);

        public void Change(Entity entity, Func<AiBrainComponent, AiBrainComponent> change) =>
            this.World.Entities.SetComponent(entity, change(this.Brain(entity)));

        public Entity Spawn(Vector2 position)
        {
            Entity actor = this.World.SpawnEntity(position, 8f);
            this.World.Entities.SetVelocity(actor, new Velocity2D(Vector2.Zero));
            this.World.Entities.SetHealth(actor, new HealthComponent(100f, 100f));
            this.World.Entities.SetComponent(actor, new AiBrainComponent(
                AiState.Idle, position, AggroRadius: 0f, AttackRange: 32f, LeashRadius: 4000f, MoveSpeed: 60f, SlowsWhenUnwatched: true));
            return actor;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.Ai.ClearWatchers();
                for (int w = 0; w < this.Watchers.Count; w++)
                {
                    this.Ai.AddWatcher(this.Watchers[w]);
                }

                _tick++;
                this.World.Tick(new FixedTickArgs(_tick, 1f / 30f, _tick / 30f));
            }
        }
    }
}
