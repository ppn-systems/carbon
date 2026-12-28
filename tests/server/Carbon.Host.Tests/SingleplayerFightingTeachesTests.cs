// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Host.Tests.ScriptedRun;
using Carbon.Abstractions.Persistence;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class SingleplayerFightingTeachesTests
{
    [Fact]
    public void MonsterKill_InSingleplayer_MovesFinishTimeByConfiguredSecondsAndSendsStatsOnce()
    {
        Fixture f = new(singleplayer: true);
        PlayerState player = f.EnterPlayer();
        f.StartTraining(player, skillId: 1);
        long beforeFinish = player.Progression.TrainingFinishUtcMs;
        f.Sink.StatsSyncs.Clear();

        f.KillMonster(player, level: 10, MonsterRank.Normal);
        f.KillMonster(player, level: 10, MonsterRank.Normal);
        f.World.StepFixedTick();

        player.Progression.TrainingFinishUtcMs.Should().Be(beforeFinish - (2L * 180_000L));
        player.IsPersistenceDirty.Should().BeTrue();
        f.Sink.StatsSyncs.Should().ContainSingle();
    }

    [Fact]
    public void MonsterKill_OnServer_DoesNotMoveFinishTime()
    {
        Fixture f = new(singleplayer: false);
        PlayerState player = f.EnterPlayer();
        f.StartTraining(player, skillId: 1);
        long beforeFinish = player.Progression.TrainingFinishUtcMs;

        f.KillMonster(player, level: 10, MonsterRank.Boss);

        player.Progression.TrainingFinishUtcMs.Should().Be(beforeFinish);
    }

    [Fact]
    public void MonsterHit_WithoutDeath_DoesNotMoveFinishTime()
    {
        Fixture f = new(singleplayer: true);
        PlayerState player = f.EnterPlayer();
        f.StartTraining(player, skillId: 1);
        long beforeFinish = player.Progression.TrainingFinishUtcMs;
        Entity monster = f.SpawnMonster(level: 10, MonsterRank.Normal, out ulong monsterNetId);

        f.World.Features.Deaths.OnHurt(player, monsterNetId, effectiveDamage: 10f, isKilled: false);

        f.World.Simulation.Entities.IsAlive(monster).Should().BeTrue();
        player.Progression.TrainingFinishUtcMs.Should().Be(beforeFinish);
    }

    [Fact]
    public void MonsterKill_SixStagesBelowCharacter_DoesNotMoveFinishTime()
    {
        Fixture f = new(singleplayer: true);
        PlayerState player = f.EnterPlayer();
        int stage = f.World.Features.ProgressionService.Config.StagePower.GetEquivalentStage(player.Power);
        stage.Should().BeGreaterThanOrEqualTo(7);
        f.StartTraining(player, skillId: 1);
        long beforeFinish = player.Progression.TrainingFinishUtcMs;

        f.KillMonster(player, level: (ushort)(stage - 6), MonsterRank.Normal);

        player.Progression.TrainingFinishUtcMs.Should().Be(beforeFinish);
    }

    [Fact]
    public void BossKill_InSingleplayer_MovesFinishTimeByBossFactor()
    {
        Fixture f = new(singleplayer: true);
        PlayerState player = f.EnterPlayer();
        f.StartTraining(player, skillId: 1);
        long nowMs = f.Clock.GetUtcNow().ToUnixTimeMilliseconds();
        long beforeFinish = nowMs + 10_000_000L;
        player.Progression.SetTraining(1, 1, beforeFinish);

        f.KillMonster(player, level: 10, MonsterRank.Boss);

        player.Progression.TrainingFinishUtcMs.Should().Be(beforeFinish - (30L * 180_000L));
    }

    [Fact]
    public void MonsterKill_ReachingFinishTime_CompletesTrainingOnceAndRaisesRank()
    {
        Fixture f = new(singleplayer: true);
        PlayerState player = f.EnterPlayer();
        f.StartTraining(player, skillId: 1);
        long nowMs = f.Clock.GetUtcNow().ToUnixTimeMilliseconds();
        player.Progression.SetTraining(1, 1, nowMs + 60_000L);

        f.KillMonster(player, level: 10, MonsterRank.Normal);
        f.KillMonster(player, level: 10, MonsterRank.Normal);

        player.Progression.IsTrainingSkill.Should().BeFalse();
        player.Progression.TrainingFinishUtcMs.Should().Be(0L);
        player.Progression.GetSkillRank(1).Should().Be(1);
    }

    private sealed class Fixture
    {
        private ulong _nextMonsterNetId = 50_000UL;

        public Fixture(bool singleplayer)
        {
            this.Clock = new ManualClock();
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                SingleplayerMode = singleplayer,
                Time = this.Clock,
            });
        }

        public ManualClock Clock { get; }

        public RecordingOutboundSink Sink { get; } = new();

        public AuthoritativeWorld World { get; }

        public PlayerState EnterPlayer()
        {
            Vector2 at = this.World.DefaultSpawnWorldPosition;
            ulong power = this.World.Features.ProgressionService.Config.StagePower.GetStagePowerThreshold(10);
            CharacterRecord hero = new(
                Guid.NewGuid(), Guid.NewGuid(), "Hero", Power: power, Look: default, PositionX: at.X, PositionY: at.Y,
                CurrentHealth: 100f, MaxHealth: 100f, SelectedHotbarSlot: 0, InventoryBlob: [],
                UpdatedAtUtc: ManualClock.DefaultStart, Potential: 1_000_000UL);
            this.World.TryEnterWorld(1UL, hero).Status.Should().Be(OpStatus.Ok);
            this.World.StepFixedTick();
            return ScriptStage.State(this.World, 1UL);
        }

        public void StartTraining(PlayerState player, ushort skillId)
        {
            long nowMs = this.Clock.GetUtcNow().ToUnixTimeMilliseconds();
            this.World.Features.ProgressionService.TryStartSkillTraining(player, skillId, nowMs).Should().Be(OpStatus.Ok);
            player.IsStatsDirty = false;
            player.IsPersistenceDirty = false;
        }

        public Entity SpawnMonster(ushort level, MonsterRank rank, out ulong monsterNetId)
        {
            monsterNetId = ++_nextMonsterNetId;
            Vector2 pos = this.World.DefaultSpawnWorldPosition + new Vector2(2f, 0f);
            Entity monster = this.World.Simulation.SpawnNetworkEntity(monsterNetId, pos, 10f);
            this.World.Simulation.Entities.SetHealth(monster, new HealthComponent(100f, 100f));
            this.World.Features.ActorsByNetworkId[monsterNetId] = new NpcActorProfile(
                EntityKind.Monster,
                ArchetypeId: 1,
                Name: "Slime",
                Level: level,
                HomePos: pos,
                MaxHealth: 100f,
                MoveSpeed: 10f,
                Radius: 10f,
                AttackDamage: 5f,
                ExperienceReward: 100UL,
                Rank: rank);
            return monster;
        }

        public void KillMonster(PlayerState player, ushort level, MonsterRank rank)
        {
            Entity monster = this.SpawnMonster(level, rank, out ulong monsterNetId);
            this.World.Features.Deaths.OnHurt(player, monsterNetId, effectiveDamage: 100f, isKilled: true);
            this.World.Features.Deaths.Die(monster);
        }
    }
}
