// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.AI.Tests;

/// <summary>How an actor gets and loses an enemy.</summary>
public sealed class ThreatRulesTests
{
    private const uint ActorLayer = 4;

    private readonly WorldSimulation _world = new(tickRate: 30);
    private readonly Entity[] _scratch = new Entity[16];

    [Theory]
    [InlineData(AiState.Idle, false, true)]
    [InlineData(AiState.Patrol, false, true)]
    [InlineData(AiState.Flee, false, false)]
    [InlineData(AiState.ReturnHome, false, false)]
    [InlineData(AiState.Idle, true, false)]
    public void Struck_ActorWithoutPackNearby_AnswersByTheRuleOfAPack(AiState state, bool dead, bool answers)
    {
        Entity attacker = this.Prey(new Vector2(20f, 0f));
        Entity victim = this.Actor(Vector2.Zero);
        Entity ally = this.Actor(new Vector2(0f, 100f), brain => brain with { State = state });
        if (dead)
        {
            _world.Entities.SetHealth(ally, new HealthComponent(0f, 100f));
        }

        this.Strike(victim, attacker, 10f);

        this.Threat(ally).Should().Be(answers ? 8f : 0f);
        this.Brain(ally).State.Should().Be(answers ? AiState.Chase : state);
        this.Brain(ally).TargetEntity.Should().Be(answers ? attacker : Entity.Null);
    }

    [Theory]
    [InlineData(164f, true)]
    [InlineData(166f, false)]
    public void Struck_ActorWithoutPack_IsHeardWithin160OfItsBody(float distance, bool heard)
    {
        Entity attacker = this.Prey(new Vector2(20f, 0f));
        Entity victim = this.Actor(Vector2.Zero);
        Entity ally = this.Actor(new Vector2(0f, distance));

        this.Strike(victim, attacker, 10f);

        (this.Threat(ally) > 0f).Should().Be(heard);
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1, 2, false)]
    [InlineData(1, 0, false)]
    public void Struck_ActorWithPack_CallsItsOwnOnly(int pack, int allyPack, bool heard)
    {
        Entity attacker = this.Prey(new Vector2(20f, 0f));
        Entity victim = this.Actor(Vector2.Zero);
        Entity ally = this.Actor(new Vector2(0f, 220f));
        _world.Entities.SetComponent(victim, new AiTacticsComponent(PackId: (ushort)pack, AssistRadius: 300f));
        _world.Entities.SetComponent(ally, new AiTacticsComponent(PackId: (ushort)allyPack, AssistRadius: 300f));

        this.Strike(victim, attacker, 10f);

        this.Threat(ally).Should().Be(heard ? 8f : 0f);
        this.Threat(victim).Should().Be(20f);
    }

    [Theory]
    [InlineData(255f, AiState.Chase)]
    [InlineData(256f, AiState.ReturnHome)]
    public void Struck_OnTheWayHome_TurnsRoundOnlyWellWithinItsLeash(float fromHome, AiState expected)
    {
        Entity attacker = this.Prey(new Vector2(20f, 0f));
        Entity victim = this.Actor(Vector2.Zero, brain => brain with
        {
            State = AiState.ReturnHome,
            HomePosition = new Vector2(fromHome, 0f),
            LeashRadius = 300f,
        });

        this.Strike(victim, attacker, 10f);

        this.Brain(victim).State.Should().Be(expected);
    }

    [Theory]
    [InlineData(AiState.Chase, true)]
    [InlineData(AiState.Attack, true)]
    [InlineData(AiState.Flee, false)]
    public void Struck_WithNoTarget_IsToldWhoUnlessItFlees(AiState state, bool told)
    {
        Entity attacker = this.Prey(new Vector2(20f, 0f));
        Entity victim = this.Actor(Vector2.Zero, brain => brain with { State = state, RepathCooldownTicks = 9 });

        this.Strike(victim, attacker, 10f);

        this.Brain(victim).TargetEntity.Should().Be(told ? attacker : Entity.Null);
        this.Brain(victim).State.Should().Be(state);
        this.Brain(victim).RepathCooldownTicks.Should().Be(told ? 0U : 9U);
    }

    [Theory]
    [InlineData(false, AiState.ReturnHome)]
    [InlineData(true, AiState.Idle)]
    public void Forget_TheOnlyEnemy_GivesUpTheFight(bool marches, AiState expected)
    {
        Entity enemy = this.Prey(new Vector2(20f, 0f));
        Entity actor = this.Actor(Vector2.Zero, brain => brain with
        {
            State = AiState.Attack,
            TargetEntity = enemy,
            Marches = marches,
            StuckTicks = 150,
            LastProgressPosition = new Vector2(3f, 3f),
            UnstuckStrafeSign = 1,
            ChaseTicks = 40,
        });
        this.AddThreat(actor, enemy, 5f);

        EnemyLoss.Forget(_world.Entities, actor, enemy);

        AiBrainComponent brain = this.Brain(actor);
        (brain.State, brain.TargetEntity).Should().Be((expected, Entity.Null));
        (brain.StuckTicks, brain.LastProgressPosition, brain.UnstuckStrafeSign, brain.ChaseTicks)
            .Should().Be((0, Vector2.Zero, 0, 0U));
        this.Threat(actor, enemy).Should().Be(0f);
    }

    [Fact]
    public void Forget_OneOfTwoEnemies_TurnsToTheOther()
    {
        Entity gone = this.Prey(new Vector2(20f, 0f));
        Entity other = this.Prey(new Vector2(-20f, 0f));
        Entity actor = this.Actor(Vector2.Zero, brain => brain with { State = AiState.Attack, TargetEntity = gone, ChaseTicks = 7 });
        this.AddThreat(actor, gone, 50f);
        this.AddThreat(actor, other, 5f);

        EnemyLoss.Forget(_world.Entities, actor, gone);

        (this.Brain(actor).State, this.Brain(actor).TargetEntity, this.Brain(actor).ChaseTicks).Should().Be((AiState.Chase, other, 0U));
    }

    [Fact]
    public void Forget_SomeoneItWasNotAfter_ChangesNothingButTheTable()
    {
        Entity gone = this.Prey(new Vector2(20f, 0f));
        Entity other = this.Prey(new Vector2(-20f, 0f));
        Entity actor = this.Actor(Vector2.Zero, brain => brain with { State = AiState.Attack, TargetEntity = other });
        this.AddThreat(actor, gone, 50f);
        AiBrainComponent before = this.Brain(actor);

        EnemyLoss.Forget(_world.Entities, actor, gone);

        this.Brain(actor).Should().Be(before);
        this.Threat(actor, gone).Should().Be(0f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TurnAway_GoesForTheOtherOnlyWhenItWasAfterWhoIsGone(bool afterGone)
    {
        Entity gone = this.Prey(new Vector2(20f, 0f));
        Entity instead = this.Prey(new Vector2(-20f, 0f));
        Entity third = this.Prey(new Vector2(0f, 40f));
        Entity actor = this.Actor(Vector2.Zero, brain => brain with { State = AiState.Attack, TargetEntity = afterGone ? gone : third });
        this.AddThreat(actor, gone, 50f);

        EnemyLoss.TurnAway(_world.Entities, actor, gone, instead);

        this.Brain(actor).TargetEntity.Should().Be(afterGone ? instead : third);
        this.Brain(actor).State.Should().Be(AiState.Attack);
        this.Threat(actor, gone).Should().Be(0f);
    }

    [Fact]
    public void Join_WithAQuarry_ChasesItAndHoldsItAgainstThem()
    {
        Entity quarry = this.Prey(new Vector2(900f, 0f));
        Entity joiner = this.Actor(Vector2.Zero);

        FightJoining.Join(_world.Entities, joiner, quarry);

        (this.Brain(joiner).State, this.Brain(joiner).TargetEntity).Should().Be((AiState.Chase, quarry));
        this.Threat(joiner, quarry).Should().Be(1f);
    }

    [Fact]
    public void Join_WithoutAQuarry_DoesNothing()
    {
        Entity joiner = this.Actor(Vector2.Zero);
        AiBrainComponent before = this.Brain(joiner);

        FightJoining.Join(_world.Entities, joiner, Entity.Null);

        this.Brain(joiner).Should().Be(before);
        this.Threat(joiner).Should().Be(0f);
    }

    private Entity Prey(Vector2 position)
    {
        Entity prey = _world.SpawnEntity(position, 5f);
        _world.Entities.SetCollider(prey, new Collider2D(ColliderKind.Circle, Radius: 5f, Layer: 2));
        _world.Entities.SetHealth(prey, new HealthComponent(100f, 100f));
        return prey;
    }

    private Entity Actor(Vector2 position, Func<AiBrainComponent, AiBrainComponent>? change = null)
    {
        Entity actor = _world.SpawnEntity(position, 5f);
        _world.Entities.SetCollider(actor, new Collider2D(ColliderKind.Circle, Radius: 5f, Layer: ActorLayer));
        _world.Entities.SetHealth(actor, new HealthComponent(100f, 100f));
        AiBrainComponent brain = new(AiState.Idle, position, AggroRadius: 80f, AttackRange: 18f, LeashRadius: 1000f, MoveSpeed: 60f);
        _world.Entities.SetComponent(actor, change is null ? brain : change(brain));

        // The call for help looks in the spatial grid, which a tick fills.
        _world.Tick(new Carbon.Simulation.Clock.FixedTickArgs(1UL, 1f / 30f, 1d / 30d));
        return actor;
    }

    private void Strike(Entity victim, Entity attacker, float damage) =>
        BlowResponse.Struck(_world, victim, attacker, damage, ActorLayer, _scratch);

    private AiBrainComponent Brain(Entity actor) => _world.Entities.GetComponent<AiBrainComponent>(actor);

    private void AddThreat(Entity actor, Entity enemy, float amount) =>
        _world.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(actor, static () => new ThreatTable()).AddThreat(enemy, amount);

    private float Threat(Entity actor, Entity enemy) =>
        _world.Entities.GetAttachmentStore<ThreatTable>().TryGet(actor, out ThreatTable? table) ? table.GetThreat(enemy) : 0f;

    // What the actor holds against everyone.
    private float Threat(Entity actor)
    {
        float sum = 0f;
        foreach (int slot in _world.Entities.GetPool<Collider2D>().EntitySlots)
        {
            sum += this.Threat(actor, _world.Entities.GetEntity(slot));
        }

        return sum;
    }
}
