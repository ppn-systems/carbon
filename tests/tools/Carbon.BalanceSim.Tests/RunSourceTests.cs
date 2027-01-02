// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Entities.Presence;
using Carbon.Progression.Quests;
using Carbon.Testing;
using Carbon.Items.Tower;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>What the run takes beside hunting: what the engine's tables give, once, at the cost of its time.</summary>
public sealed class RunSourceTests
{
    private static readonly Lazy<BalanceContent> s_content = new(() => BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory));

    [Fact]
    public void Quests_EachIsPaidOnce_WithItsRewardAndATrip()
    {
        Rig rig = new(s_content.Value);
        QuestLine quests = rig.Quests(towerCleared: 30, bossKills: 1);
        QuestDefinition[] paid = [.. rig.Chain.Where(q => q.Kind != QuestGoalKind.RiftTier)];

        quests.Collect(200);
        quests.Collect(200);

        quests.Completed.Should().Be(rig.Chain.Length);
        rig.State.Hero.Power.Should().Be(rig.StartPower + (ulong)paid.Sum(q => q.Xp));
        rig.State.Wallet.Gold.Should().Be(rig.StartGold + paid.Sum(q => q.Gold));
        rig.State.SourceSeconds.Should().Be(paid.Length * BalanceProfile.Fast.BountyTripSeconds);
    }

    [Fact]
    public void Quests_AreHandedInAtTheLevelTheyAreMeantFor()
    {
        Rig rig = new(s_content.Value);
        QuestLine quests = rig.Quests(towerCleared: 30, bossKills: 1);
        int level = rig.Chain[30].RecommendedLevel;
        int due = rig.Chain.TakeWhile(q => q.RecommendedLevel <= level).Count();

        quests.Collect(level);
        quests.Completed.Should().Be(due);
        quests.Collect(level - 1);

        quests.Completed.Should().Be(due, "a level never takes a quest back");
    }

    [Fact]
    public void Quests_ATowerGoalNotReached_HoldsTheChain()
    {
        Rig rig = new(s_content.Value);
        QuestLine quests = rig.Quests(towerCleared: 0, bossKills: 1);

        quests.Collect(200);

        quests.Completed.Should().Be(Array.FindIndex(rig.Chain, q => q.Kind == QuestGoalKind.TowerFloor));
    }

    [Fact]
    public void Tower_AStrongHero_IsPaidForEveryFloorOnce()
    {
        Rig rig = new(s_content.Value, explicitStage: 60);
        TowerClimb tower = new(s_content.Value, BalanceProfile.Fast, rig.State, new TowerFloorClock(s_content.Value, rig.Combat));

        tower.Collect();
        int first = tower.HighestCleared;
        long firstGold = rig.State.Wallet.Gold - rig.StartGold;
        for (int week = 1; week <= 40; week++)
        {
            rig.State.Seconds += BalanceProfile.Fast.HoursPerWeek * 3600d;
            tower.Collect();
        }

        int passed = tower.HighestCleared;
        long all = rig.State.Wallet.Gold - rig.StartGold;
        rig.State.Seconds += BalanceProfile.Fast.HoursPerWeek * 3600d;
        tower.Collect();

        first.Should().Be(TowerRules.ChestFloors + 1, "a visit climbs a few new floors");
        firstGold.Should().BePositive();
        passed.Should().BeGreaterThan(30, "the tower has no top");
        TowerRules.LevelOf(passed).Should().BeLessThanOrEqualTo(60 - TowerClimb.LevelsInHand, "no new floor nearer the hero's stage than that");
        tower.HighestCleared.Should().Be(passed, "the same hero gets no further");
        (rig.State.Wallet.Gold - rig.StartGold).Should().Be(all, "a floor passed before pays nothing");
    }

    [Fact]
    public void Tower_ABossFloorNotClearedInTime_PaysNothing()
    {
        BalanceContent content = EditedConfig.Load("tower.json", json => json["floorSeconds"] = 1);
        Rig rig = new(content);
        TowerClimb tower = new(content, BalanceProfile.Fast, rig.State, new TowerFloorClock(content, rig.Combat));

        tower.Collect();

        tower.HighestCleared.Should().Be(0);
        rig.State.Wallet.Gold.Should().Be(rig.StartGold);
        rig.State.SourceSeconds.Should().Be(0d);
    }

    [Fact]
    public void WorldBoss_OneTurnInEachPeriodPlayed_PaysTheRollAndTheExperienceOfALairBoss()
    {
        Rig rig = new(s_content.Value, explicitStage: 150);
        WorldBossTurns boss = rig.WorldBoss();
        double period = s_content.Value.Economy.WorldBoss!.Settings.PeriodSeconds;

        boss.Collect();
        boss.Kills.Should().Be(0);
        rig.State.Seconds = 2d * period;
        boss.Collect();

        boss.Kills.Should().Be(2);
        rig.State.Hero.Power.Should().BeGreaterThan(rig.StartPower);
        rig.State.Wallet.Gold.Should().BeGreaterThan(rig.StartGold);
        rig.State.SourceSeconds.Should().BeGreaterThan(2d * BalanceProfile.Fast.BossSearchSeconds);
    }

    [Fact]
    public void Maps_ABossMapIsDugOnce_ForTheGoldOfItsTreasureAndTheWayThere()
    {
        BalanceContent content = EditedConfig.Load("treasure.json", json =>
        {
            json["bossMapChance"] = 1;
            foreach (System.Text.Json.Nodes.JsonNode? map in json["maps"]!.AsArray())
            {
                map!["nextMapChance"] = 0;
            }
        });
        Rig rig = new(content);
        MapDigs maps = new(content, BalanceProfile.Fast, rig.State, ProgressionSimulator.RunKey(1UL));

        maps.Dig();
        rig.State.SourceSeconds.Should().Be(0d);
        maps.Note(MonsterRank.Boss, monsterLevel: 1, heroStage: 1);
        maps.Note(MonsterRank.Normal, monsterLevel: 1, heroStage: 1);
        maps.Held.Should().Be(1);
        maps.Dig();

        maps.Held.Should().Be(0);
        (rig.State.Wallet.Gold - rig.StartGold).Should().BeInRange(content.Economy.Treasure!.Maps[0].MinGold, content.Economy.Treasure.Maps[0].MaxGold);
        rig.State.SourceSeconds.Should().Be(BalanceProfile.Fast.BossSearchSeconds + content.Economy.Treasure.Settings.DigSeconds);
    }

    private sealed class Rig
    {
        private readonly BalanceContent _content;
        private readonly PowerIncome _power;

        public Rig(BalanceContent content, int explicitStage = 1)
        {
            _content = content;
            ProgressionSimulator simulator = new(content, BalanceProfile.Fast);
            this.State = simulator.State;
            this.Combat = simulator.Combat;
            if (explicitStage > 1)
            {
                BuildSearch search = new(content, BalanceProfile.Fast, simulator.Combat, simulator.Ladder);
                ulong power = content.Progression.StagePower.GetStagePowerThreshold(explicitStage);
                CharacterLoadout dressed = search.Dress(simulator.Ladder.TierCount, explicitStage, 10, enchant: true, explicitPower: power);
                this.State.Hero.Level = explicitStage;
                this.State.Hero.Power = power;
                for (int slot = 0; slot < dressed.Equipment.Capacity; slot++)
                {
                    this.State.Hero.Equipment.SetSlot(slot, dressed.Equipment.GetSlot(slot));
                }

                this.State.Hero.AllocateAttributes(content.Progression, BalanceProfile.Fast.AttributeSplit, power);
            }

            this.State.RefreshStats();
            _power = new PowerIncome(this.State, new Training(BalanceProfile.Fast, content.Progression, this.State));
            this.StartPower = this.State.Hero.Power;
            this.StartGold = this.State.Wallet.Gold;
        }

        public CharacterState State { get; }

        public CombatModel Combat { get; }

        public ulong StartPower { get; }

        public long StartGold { get; }

        public QuestDefinition[] Chain => [.. Enumerable.Range(0, _content.Quests.Count).Select(i => _content.Quests[i])];

        public QuestLine Quests(int towerCleared, int bossKills) =>
            new(_content, BalanceProfile.Fast, this.State, _power, () => towerCleared, () => bossKills);

        public WorldBossTurns WorldBoss() =>
            new(_content, BalanceProfile.Fast, this.State, this.Combat, _power, ProgressionSimulator.RunKey(1UL));
    }
}
