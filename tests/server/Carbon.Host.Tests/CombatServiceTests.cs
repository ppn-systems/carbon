// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System.Collections.Generic;
using System.Numerics;
using System;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Replication;
using Carbon.Combat.Components;
using Carbon.Combat.Damage;
using Carbon.Combat.Stats;
using Carbon.Combat.Statuses.Config;
using Carbon.Combat.Statuses;
using Carbon.Creatures.Components;
using Carbon.Items.Containers;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class CombatServiceTests
{
    private const uint MonsterLayer = 2U;
    private const ulong Viewer = 77UL;

    [Fact]
    public void RollCriticalHit_IsDeterministicAndBoundedByTheChance()
    {
        GameplayKey key = TestGameplayEntropy.Key(3UL);
        CombatService.RollCriticalHit(0f, key, 10UL, 900UL, 123U).Should().BeFalse();
        CombatService.RollCriticalHit(1f, key, 10UL, 900UL, 123U).Should().BeTrue();
        CombatService.RollCriticalHit(0.5f, key, 10UL, 900UL, 99U).Should().Be(CombatService.RollCriticalHit(0.5f, key, 10UL, 900UL, 99U));
    }

    [Fact]
    public void ApplyMonsterHits_SurvivingMonster_TakesDamageAggroesAndIsKnockedBack()
    {
        Harness h = new();
        Entity mob = h.SpawnMonster(500UL, new Vector2(20f, 0f), health: 50f);

        bool damaged = h.Combat.ApplyMonsterHits(h.Player, Vector2.Zero, Vector2.UnitX, [mob], 10f, isCritical: true, knockbackSpeed: 135f);

        damaged.Should().BeTrue();
        h.Simulation.Entities.GetHealth(mob).Current.Should().Be(40f);
        h.Simulation.Entities.GetComponent<AiBrainComponent>(mob).State.Should().Be(AiState.Chase);
        h.Simulation.Entities.GetComponent<AiBrainComponent>(mob).TargetEntity.Should().Be(h.Player.Entity);
        h.Simulation.Entities.GetComponent<KnockbackComponent>(mob).Should().Be(new KnockbackComponent(new Vector2(135f, 0f), KnockbackComponent.DurationTicks));
        h.Simulation.Entities.GetAttachmentStore<ThreatTable>().TryGet(mob, out _).Should().BeTrue();
        OutboundCombatHit hit = h.Outbound.Pending.CombatHits.Should().ContainSingle().Subject;
        hit.DefenderNetworkId.Should().Be(500UL);
        hit.Damage.Should().Be(10f);
        hit.IsCritical.Should().BeTrue();
        hit.IsKilled.Should().BeFalse();
        h.Kills.Should().BeEmpty();
    }

    [Fact]
    public void ApplyMonsterHits_WeakenedAttacker_DealsTheConfiguredShareOfTheDamage()
    {
        Harness h = new();
        Entity mob = h.SpawnMonster(500UL, new Vector2(20f, 0f), health: 50f);
        StatusEffectCatalog catalog = StatusEffectLoader.ShippedDefaults();
        catalog.TryGetByKey("weakness", out StatusEffectDefinition weakness).Should().BeTrue();
        _ = h.Simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().GetOrAdd(h.Player.Entity, static () => new StatusEffectBuffer())
            .ApplyOrRefresh(new StatusApplication(weakness, Entity.Null, StatusSource.Monster, 106, Level: 2).ToEffect(30, 0f));

        _ = h.Combat.ApplyMonsterHits(h.Player, Vector2.Zero, Vector2.UnitX, [mob], 10f, isCritical: false, knockbackSpeed: 0f);

        h.Simulation.Entities.GetHealth(mob).Current.Should().BeApproximately(43.5f, 1e-4f, "weakness II deals 65 % of 10");
        h.Outbound.Pending.CombatHits.Should().ContainSingle().Which.Damage.Should().BeApproximately(6.5f, 1e-4f);
    }

    [Fact]
    public void ApplyMonsterHits_InvulnerableMonster_TakesNoDamage()
    {
        Harness h = new();
        Entity mob = h.SpawnMonster(500UL, new Vector2(20f, 0f), health: 50f);
        h.Simulation.Entities.SetComponent(mob, new CombatStateComponent(CrowdControlMask.Invulnerable));

        bool damaged = h.Combat.ApplyMonsterHits(h.Player, Vector2.Zero, Vector2.UnitX, [mob], 10f, isCritical: false, knockbackSpeed: 0f);

        damaged.Should().BeFalse("player hits go through CombatDamage.TryResolve, which honours invulnerability (audit DOM-1)");
        h.Simulation.Entities.GetHealth(mob).Current.Should().Be(50f);
        h.Outbound.Pending.CombatHits.Should().BeEmpty();
    }

    [Fact]
    public void ApplyMonsterHits_ArmoredMonster_UsesTheSharedArmorMitigation()
    {
        Harness h = new();
        Entity mob = h.SpawnMonster(500UL, new Vector2(20f, 0f), health: 500f);
        StatSheet sheet = h.Simulation.Entities.GetAttachmentStore<StatSheet>().GetOrAdd(mob, static () => new StatSheet());
        sheet.SetBase(StatKind.Defense, 100f);
        float expected = new ArmorDamageMitigation().Mitigate(h.Simulation, mob, 100f);

        _ = h.Combat.ApplyMonsterHits(h.Player, Vector2.Zero, Vector2.UnitX, [mob], 100f, isCritical: false, knockbackSpeed: 0f);

        expected.Should().BeApproximately(50f, 1e-3f);
        h.Simulation.Entities.GetHealth(mob).Current.Should().BeApproximately(500f - expected, 1e-3f);
    }

    [Fact]
    public void ApplyMonsterHits_DealingDamage_MarksTheAttackerInCombat()
    {
        Harness h = new() { Tick = 4321UL };
        Entity mob = h.SpawnMonster(500UL, new Vector2(20f, 0f), health: 50f);

        _ = h.Combat.ApplyMonsterHits(h.Player, Vector2.Zero, Vector2.UnitX, [mob], 10f, isCritical: false, knockbackSpeed: 0f);

        h.Player.LastCombatDamageTick.Should().Be(4321UL, "attacking pauses out-of-combat regeneration just like being hit");
    }

    [Fact]
    public void ApplyMonsterHits_WallInTheWay_LeavesTheAttackerOutOfCombat()
    {
        Harness h = new() { Tick = 4321UL };
        Entity mob = h.SpawnMonster(500UL, new Vector2(20f, 0f), health: 50f);
        h.Physics.WallHit = true;

        _ = h.Combat.ApplyMonsterHits(h.Player, Vector2.Zero, Vector2.UnitX, [mob], 10f, isCritical: false, knockbackSpeed: 0f);

        h.Player.LastCombatDamageTick.Should().Be(0UL);
    }

    [Fact]
    public void ApplyMonsterHits_IdlePackmateNearby_JoinsTheChase()
    {
        Harness h = new();
        Entity mob = h.SpawnMonster(500UL, new Vector2(20f, 0f), health: 50f);
        Entity ally = h.SpawnMonster(501UL, new Vector2(60f, 0f), health: 50f);

        _ = h.Combat.ApplyMonsterHits(h.Player, Vector2.Zero, Vector2.UnitX, [mob], 10f, isCritical: false, knockbackSpeed: 0f);

        h.Simulation.Entities.GetComponent<AiBrainComponent>(ally).State.Should().Be(AiState.Chase);
        h.Simulation.Entities.GetHealth(ally).Current.Should().Be(50f, "packmates are alerted, not hit");
    }

    [Fact]
    public void ApplyMonsterHits_LethalHit_RunsTheKillHandlerThenDespawns()
    {
        Harness h = new();
        Entity mob = h.SpawnMonster(500UL, new Vector2(20f, 0f), health: 5f);

        _ = h.Combat.ApplyMonsterHits(h.Player, Vector2.Zero, Vector2.UnitX, [mob], 10f, isCritical: false, knockbackSpeed: 135f);

        h.Kills.Should().Equal((500UL, new Vector2(20f, 0f)));
        h.Damages.Should().Equal((500UL, 5f, true));
        h.Simulation.Entities.IsAlive(mob).Should().BeFalse();
        h.Outbound.Pending.CombatHits.Should().ContainSingle().Which.IsKilled.Should().BeTrue();
    }

    [Fact]
    public void ApplyMonsterHits_NonLethalHit_InvokesDamageHandlerBeforeKill()
    {
        Harness h = new();
        Entity mob = h.SpawnMonster(500UL, new Vector2(20f, 0f), health: 50f);

        _ = h.Combat.ApplyMonsterHits(h.Player, Vector2.Zero, Vector2.UnitX, [mob], 18f, isCritical: false, knockbackSpeed: 0f);

        h.Damages.Should().Equal((500UL, 18f, false));
        h.Kills.Should().BeEmpty();
    }

    [Fact]
    public void ApplyMonsterHits_LeavingOneHealth_CapsTheBlowAtAllButThatPoint()
    {
        Harness h = new();
        Entity mob = h.SpawnMonster(500UL, new Vector2(20f, 0f), health: 20.3f);

        _ = h.Combat.ApplyMonsterHits(h.Player, Vector2.Zero, Vector2.UnitX, [mob], 100f, false, 0f, leavesOneHealth: true);

        h.Simulation.Entities.GetHealth(mob).Current.Should().Be(1f);
        h.Outbound.Pending.CombatHits.Should().ContainSingle().Which.IsKilled.Should().BeFalse();
        h.Kills.Should().BeEmpty();
    }

    [Fact]
    public void ApplyMonsterHits_LeavingOneHealthOnAMonsterThatHasOnlyThat_IsNoHitAtAll()
    {
        Harness h = new() { Tick = 4321UL };
        Entity mob = h.SpawnMonster(500UL, new Vector2(20f, 0f), health: 1f);
        Entity ally = h.SpawnMonster(501UL, new Vector2(60f, 0f), health: 50f);

        bool damaged = h.Combat.ApplyMonsterHits(h.Player, Vector2.Zero, Vector2.UnitX, [mob], 10f, false, 0f, leavesOneHealth: true);

        damaged.Should().BeFalse();
        h.Simulation.Entities.GetHealth(mob).Current.Should().Be(1f);
        h.Outbound.Pending.CombatHits.Should().BeEmpty("a hit of no damage is shown as a miss");
        h.Damages.Should().BeEmpty();
        h.Player.LastCombatDamageTick.Should().Be(0UL);
        h.Simulation.Entities.GetAttachmentStore<ThreatTable>().TryGet(mob, out _).Should().BeFalse();
        h.Simulation.Entities.GetComponent<AiBrainComponent>(ally).State.Should().Be(AiState.Idle);
    }

    [Fact]
    public void ApplyMonsterHits_WallInTheWay_DoesNotHit()
    {
        Harness h = new();
        h.Physics.WallHit = true;
        Entity mob = h.SpawnMonster(500UL, new Vector2(40f, 0f), health: 50f);

        h.Combat.ApplyMonsterHits(h.Player, Vector2.Zero, Vector2.UnitX, [mob], 10f, false, 135f).Should().BeFalse();

        h.Simulation.Entities.GetHealth(mob).Current.Should().Be(50f);
        h.Outbound.Pending.CombatHits.Should().BeEmpty();
    }

    [Fact]
    public void QueueSkillCast_PlayersNearby_BroadcastsTheCastAimedSixtyFourPixelsOut()
    {
        Harness h = new();

        h.Combat.QueueSkillCast(new Vector2(10f, 20f), Vector2.UnitY, 900UL, 3);

        OutboundSkillCast cast = h.Outbound.Pending.SkillCasts.Should().ContainSingle().Subject;
        (cast.AimX, cast.AimY).Should().Be((10f, 84f));
        h.Outbound.Pending.Recipients[cast.RecipientsOffset].Should().Be(Viewer);
    }

    [Fact]
    public void QueueCombatHit_NobodyNearby_SendsNothing()
    {
        Harness h = new() { NobodyNearby = true };

        h.Combat.QueueCombatHit(Vector2.Zero, 1UL, 2UL, 5f, 10f, false, false);

        h.Outbound.Pending.CombatHits.Should().BeEmpty();
        h.Outbound.Pending.Recipients.Should().BeEmpty();
    }

    [Theory]
    [InlineData(100f, null, 100f)] // open ground: the whole way
    [InlineData(100f, 70f, 58f)] // stopped: 12 short of what stops the body
    [InlineData(100f, 5f, 0f)] // nearer than that: stays
    [InlineData(1f, null, 0f)] // too short to be a dash
    public void ComputeDashLanding_LandsShortOfWhatStopsTheBody(float distance, float? wall, float travelled)
    {
        Harness h = new();
        h.Physics.HitDistance = wall;

        Vector2 landing = h.Combat.ComputeDashLanding(new Vector2(10f, 20f), new Vector2(0f, 3f), distance, 9U);

        landing.Should().Be(new Vector2(10f, 20f + travelled));
        if (distance > 1f)
        {
            h.Physics.WayRay.Should().Be((110f, 9U), "the way is looked at 10 past the distance, with the body's mask");
        }
    }

    [Theory]
    [InlineData(100f, null, 100f)]
    [InlineData(100f, 70f, 64f)] // hidden: 6 short of what hides it
    [InlineData(100f, 2f, 0f)]
    [InlineData(1f, null, 0f)]
    public void ComputeGroundCastPoint_LandsShortOfWhatHidesIt(float distance, float? wall, float travelled)
    {
        Harness h = new();
        h.Physics.HitDistance = wall;

        Vector2 point = h.Combat.ComputeGroundCastPoint(new Vector2(10f, 20f), new Vector2(0f, 3f), distance);

        point.Should().Be(new Vector2(10f, 20f + travelled));
        if (distance > 1f)
        {
            h.Physics.SightLength.Should().Be(100f);
        }
    }

    [Fact]
    public void AimLanding_NoDirection_StaysWhereItStarts()
    {
        Harness h = new();

        h.Combat.ComputeDashLanding(new Vector2(10f, 20f), Vector2.Zero, 100f, 9U).Should().Be(new Vector2(10f, 20f));
        h.Combat.ComputeGroundCastPoint(new Vector2(10f, 20f), Vector2.Zero, 100f).Should().Be(new Vector2(10f, 20f));
    }

    private sealed class Harness
    {
        public Harness()
        {
            this.Combat = new CombatService(
                this.Simulation,
                this.Physics,
                MonsterLayer,
                this.Outbound,
                (_, output) =>
                {
                    output.Clear();
                    if (!this.NobodyNearby)
                    {
                        output.Add(Viewer);
                    }
                },
                monster =>
                {
                    _ = this.Simulation.TryGetNetworkIdentity(monster, out NetworkIdentity identity);
                    this.Kills.Add((identity.NetworkId, this.Simulation.Entities.GetTransform(monster).Position));
                    this.Simulation.DespawnEntity(monster);
                },
                this.Clock,
                onMonsterDamaged: (_, netId, dmg, killed) => this.Damages.Add((netId, dmg, killed)));

            ConnectedPlayerSession session = new(9UL, Guid.NewGuid(), Guid.NewGuid(), "Tester", 900UL, 0, 0);
            CharacterRecord character = new(
                session.CharacterId, session.AccountId, "Tester", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
            this.Player = new PlayerState(session, this.Simulation.SpawnNetworkEntity(900UL, Vector2.Zero, 7f), character, new InventoryContainer(4));
        }

        public WorldSimulation Simulation { get; } = new();

        public WorldTickClock Clock { get; } = TestClock.At(1UL);

        public ulong Tick
        {
            get => this.Clock.CurrentTick;
            set => this.Clock.WindTo(value);
        }

        public FakePhysics Physics { get; } = new();

        public OutboundTickBuffer Outbound { get; } = new();

        public CombatService Combat { get; }

        public PlayerState Player { get; }

        public bool NobodyNearby { get; set; }

        public List<(ulong NetworkId, Vector2 Position)> Kills { get; } = [];

        public List<(ulong NetworkId, float Damage, bool Killed)> Damages { get; } = [];

        public Entity SpawnMonster(ulong netId, Vector2 position, float health)
        {
            Entity mob = this.Simulation.SpawnNetworkEntity(netId, position, 8f);
            this.Simulation.Entities.SetCollider(mob, new Collider2D(ColliderKind.Circle, 8f, false, MonsterLayer, 0U));
            this.Simulation.Entities.SetHealth(mob, new HealthComponent(health, health));
            this.Simulation.Entities.SetVelocity(mob, new Velocity2D(0f, 0f, 0f));
            this.Simulation.Entities.SetComponent(mob, new AiBrainComponent(AiState.Idle, position, 100f, 20f, 300f, 50f));
            return mob;
        }
    }

    private sealed class FakePhysics : IWorldPhysics2D
    {
        public bool WallHit { get; set; }

        public float GetMoveSpeedMultiplier(Vector2 worldPosition) => 1f;

        public bool ResolveCircleCollision(ref Vector2 position, float radius, uint terrainMask, out Vector2 pushNormal)
        {
            pushNormal = Vector2.Zero;
            return false;
        }

        public float? HitDistance { get; set; }

        public float SightLength { get; private set; }

        public (float Length, uint Mask) WayRay { get; private set; }

        public bool RaycastSight(in Ray2D ray, out RaycastHit2D hit)
        {
            this.SightLength = ray.MaxDistance;
            hit = new RaycastHit2D(true, this.HitDistance ?? 0f, default, default);
            return this.WallHit || this.HitDistance.HasValue;
        }

        public bool RaycastWay(in Ray2D ray, uint terrainMask, out RaycastHit2D hit)
        {
            this.WayRay = (ray.MaxDistance, terrainMask);
            return this.RaycastSight(in ray, out hit);
        }
    }
}
