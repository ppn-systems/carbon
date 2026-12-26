// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.AI.Threat;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Bounties;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Structures;
using Carbon.Progression.Achievements;
using Carbon.Progression.Quests;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>The scheduled world boss through a real world (ADR-102).</summary>
public sealed class WorldBossWorldTests(ITestOutputHelper output)
{
    [Fact]
    public void Schedule_AnnouncesTenMinutesAheadThenRaisesTheBossFarFromEveryone()
    {
        WorldBossFixture f = new();

        f.Step();
        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.None, "eleven minutes ahead is too early");
        f.Sink.WorldBossStatuses.Should().BeEmpty("nothing about the spot leaves before the announcement");

        f.At(-600);

        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.Announced);
        f.LastStatus().Phase.Should().Be(WorldBossPhase.Announced);
        f.LastStatus().TimeLeftMs.Should().Be(600_000U);
        new Vector2(f.LastStatus().X, f.LastStatus().Y).Should().Be(f.World.WorldBoss.WorldBossSpot);
        (Vector2.Distance(f.World.WorldBoss.WorldBossSpot, f.World.DefaultSpawnWorldPosition) / 32f).Should().BeInRange(80f, 400f);
        f.Notices.Received(1).Notify(1UL, SystemNoticeKind.WorldBossAnnounced, AnyArgs());

        f.At(0);
        f.Step(20 * 60 * 30 / 4);

        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.Active, "a boss nobody is near stays in the world");
        f.World.Simulation.Entities.IsAlive(f.World.WorldBoss.WorldBossEntity).Should().BeTrue();
        f.World.WorldBoss.WorldBossLevel.Should().Be(10, "the median stage is raised to the minimum");
        f.BossMaxHealth.Should().BeApproximately(f.World.WorldBoss.WorldBossLairHealth * 3f, 1f);
    }

    [Fact]
    public void SecondFighter_SendsTheRaisedMaximumToThoseWhoAlreadySeeTheBoss()
    {
        WorldBossFixture f = new(players: 2);
        f.Raise();
        f.Move(1UL, f.BossPosition);
        f.Move(2UL, f.BossPosition);
        f.Step();
        ulong boss = f.World.WorldBoss.NetworkId;
        float alone = f.BossMaxHealth;
        f.World.WorldBoss.TryRecordBlowLocked(f.Player(1UL), boss, 1f).Should().BeTrue();
        f.Step();
        f.Sink.MaxHealthChanges.Clear();

        f.World.WorldBoss.TryRecordBlowLocked(f.Player(2UL), boss, 1f).Should().BeTrue();
        f.Step();

        f.BossMaxHealth.Should().BeGreaterThan(alone);
        (ulong[] recipients, _, float max) = f.Sink.MaxHealthChanges.Should().ContainSingle(c => c.EntityNetworkId == boss).Subject;
        recipients.Should().BeEquivalentTo([1UL, 2UL]);
        max.Should().Be(f.BossMaxHealth);
    }

    [Fact]
    public void Search_RunsOverManyTicksAheadOfTheAnnouncement()
    {
        WorldBossFixture f = new();
        f.Clock.Now = DateTimeOffset.UnixEpoch.AddSeconds((1000L * WorldBossFixture.Period) - 700);

        int searching = 0;
        for (int i = 0; i < 90 * 30; i++)
        {
            f.Step(1);
            searching += f.World.WorldBoss.WorldBossSearching ? 1 : 0;
        }

        f.World.WorldBoss.WorldBossSearching.Should().BeFalse();
        searching.Should().BeGreaterThan(5, "a try is spread over several ticks");
        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.None, "nothing is said before the announcement is due");
        f.Sink.WorldBossStatuses.Should().BeEmpty();
        f.At(-600);
        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.Announced);
    }

    [Fact]
    public void Restart_KeepsTheTurnsChoiceWhileAnnouncedAndDropsARunningFight()
    {
        WorldBossFixture first = new();
        first.At(-600);
        WorldBossFixture announced = new(now: DateTimeOffset.UnixEpoch.AddSeconds((1000L * WorldBossFixture.Period) - 300));
        announced.Step();
        announced.Settle();

        announced.World.WorldBoss.WorldBossSpot.Should().Be(first.World.WorldBoss.WorldBossSpot);
        announced.World.WorldBoss.WorldBossArchetype.Should().Be(first.World.WorldBoss.WorldBossArchetype);

        WorldBossFixture during = new(now: DateTimeOffset.UnixEpoch.AddSeconds((1000L * WorldBossFixture.Period) + 60));
        during.Step();
        during.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.None, "a running turn is cancelled");
        during.At(-600, turn: 1001);
        during.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.Announced, "the next turn comes on time");
    }

    [Fact]
    public void ClockSteps_PastAFightSkipsIt_AndBackwardsNeverRunsItTwice()
    {
        WorldBossFixture f = new();
        f.At(-600);
        f.At(1300);
        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.None);
        f.World.WorldBoss.WorldBossEntity.IsValid.Should().BeFalse();

        f.At(-600);
        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.None, "turn 1000 was already handled");
        f.At(-600, turn: 1001);
        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.Announced);
    }

    [Fact]
    public void Turn_WithoutAValidSpot_IsSkipped()
    {
        WorldBossFixture f = new(tune: j => j["structureClearanceTiles"] = 100_000);
        f.World.Chunks.Buildings.PlaceStructure(0, 0, TestStructures.Blueprint(StructureKind.WoodFloor));

        f.At(-600);
        f.At(0);

        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.None);
        f.World.WorldBoss.WorldBossEntity.IsValid.Should().BeFalse();
        f.Sink.WorldBossStatuses.Should().BeEmpty();
    }

    [Fact]
    public void Health_GrowsWithEachNewcomer_KeepsTheShareAndStopsAtThirty()
    {
        WorldBossFixture f = new(players: 32);
        f.Raise();
        float lair = f.World.WorldBoss.WorldBossLairHealth;
        f.World.LandBlowOnWorldBoss(1UL, lair * 1.5f);
        f.Step(1);
        f.BossHealth.Should().BeApproximately(lair * 1.5f, 1f);

        f.World.LandBlowOnWorldBoss(2UL, 1f);
        f.Step(1);

        f.BossMaxHealth.Should().BeApproximately(lair * 4.8f, 1f);
        (f.BossHealth / f.BossMaxHealth).Should().BeApproximately(0.5f, 0.001f);

        for (ulong c = 3; c <= 32; c++)
        {
            f.World.LandBlowOnWorldBoss(c, 1f);
        }

        f.Step(1);
        f.BossMaxHealth.Should().BeApproximately(lair * 3f * (1f + (0.6f * 29f)), 16f);
    }

    [Fact]
    public void Reward_GoesToDamageOrToBlowsWithTimeNear_AndNotToAlmost()
    {
        WorldBossFixture f = new(players: 5);
        f.Raise();
        for (ulong c = 3; c <= 5; c++)
        {
            f.Move(c, f.BossPosition + new Vector2(64f, 0f));
        }

        // 3 and 4 stand near for a minute; 5 leaves before the minute is up.
        f.Step(50 * 30);
        f.Move(5UL, f.World.DefaultSpawnWorldPosition);
        f.Step(11 * 30);
        for (int i = 0; i < 10; i++)
        {
            f.World.LandBlowOnWorldBoss(3UL, 1f);
            f.World.LandBlowOnWorldBoss(5UL, 1f);
            if (i < 9)
            {
                f.World.LandBlowOnWorldBoss(4UL, 1f);
            }
        }

        f.Step(1);
        float max = f.BossMaxHealth;
        f.World.LandBlowOnWorldBoss(2UL, max * 0.009f);
        f.World.LandBlowOnWorldBoss(1UL, max);
        f.Step();

        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.Defeated);
        Paid(f, 1UL).Should().BeTrue("1 % of maximum health qualifies");
        Paid(f, 2UL).Should().BeFalse("0.9 % is not enough");
        Paid(f, 3UL).Should().BeTrue("10 blows and 60 s near qualify");
        Paid(f, 4UL).Should().BeFalse("9 blows are not enough");
        Paid(f, 5UL).Should().BeFalse("less than 60 s near is not enough");
        f.LastStatus(1UL).Gold.Should().Be(f.Player(1UL).Wallet.Gold);
        f.LastStatus(1UL).DamagePermille.Should().BeGreaterThan(900, "the result still states the player's share");
        f.LastStatus(2UL).DamagePermille.Should().BeInRange(1, 10);
        f.LastStatus(3UL).Qualified.Should().BeTrue();
        f.LastStatus(4UL).Qualified.Should().BeFalse();
    }

    [Fact]
    public async Task Defeat_IsAKillForQuestsAndAchievements_ForTheQualifiedOnly()
    {
        WorldBossFixture f = new(players: 2);
        AchievementProbe probe = new();
        f.World.Shared.Achievements.Set(probe.Ledger);
        int boss = 0;
        while (QuestCatalog.Embedded[boss].Id != "first_boss")
        {
            boss++;
        }

        f.Raise();
        f.Player(1UL).Quest = QuestWorldFixture.QuestAt(boss);
        f.Player(2UL).Quest = QuestWorldFixture.QuestAt(boss);
        float max = f.BossMaxHealth;
        f.World.LandBlowOnWorldBoss(2UL, 1f);
        f.World.LandBlowOnWorldBoss(1UL, max);
        f.Step();

        f.Player(1UL).Quest.Progress.Should().Be(1L);
        f.Player(2UL).Quest.Progress.Should().Be(0L, "one blow does not qualify");
        (await probe.CountAsync(f.Player(1UL).SourceCharacter.Id, AchievementCounter.MonsterKills)).Should().Be(1U);
        (await probe.CountAsync(f.Player(2UL).SourceCharacter.Id, AchievementCounter.MonsterKills)).Should().Be(0U);
        (await probe.CountAsync(f.Player(1UL).SourceCharacter.Id, AchievementCounter.WorldBossWins)).Should().Be(1U);
        (await probe.CountAsync(f.Player(2UL).SourceCharacter.Id, AchievementCounter.WorldBossWins)).Should().Be(0U);
    }

    [Fact]
    public void Reward_IsPaidOncePerCharacter_ThroughDeathRelogAndAFullBag()
    {
        WorldBossFixture f = new(players: 2, bagItems: PlayerInventoryLayout.BagLimit);
        f.Raise();
        f.World.LandBlowOnWorldBoss(2UL, f.BossMaxHealth * 0.2f);
        f.Step(1);
        f.World.LeaveWorld(2UL).Should().BeTrue();
        f.Player(1UL).IsGodMode = false;
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);
        HealthComponent hp = f.World.Simulation.Entities.GetHealth(f.Player(1UL).Entity);
        f.World.Simulation.Entities.SetHealth(f.Player(1UL).Entity, new HealthComponent(0f, hp.Max));
        f.Step();

        long first = f.Player(1UL).Wallet.Gold;
        first.Should().BePositive("a dead player is still paid");
        f.World.LyingLoot.Count.Should().BePositive("the material that does not fit drops at the feet");

        f.Enter(2UL);
        f.Step(5 * 30);

        long second = f.Player(2UL).Wallet.Gold;
        second.Should().BePositive("back within five minutes");
        f.Player(1UL).Wallet.Gold.Should().Be(first);
        int stacks = f.World.LyingLoot.Count;

        f.World.LeaveWorld(2UL);
        f.Enter(2UL);
        f.Step(5 * 30);
        f.World.LyingLoot.Count.Should().Be(stacks, "relogging does not pay again");
        f.Player(2UL).Wallet.Gold.Should().Be(second);
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(1f, true)]
    public void Reward_GivesTheSpeciesPiece_WhenItIsRolled(float chance, bool given)
    {
        WorldBossFixture f = new(tune: j => j["signatureChance"] = chance);
        f.Raise();
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);
        f.Step();

        InventoryContainer bag = f.Player(1UL).Inventory;
        string[] pieces = [.. f.Economy.WorldBoss!.Settings.Species.Select(s => s.Signature)];
        Enumerable.Range(0, bag.Capacity)
            .Count(i => !bag.GetSlot(i).IsEmpty && pieces.Contains(f.Economy.ItemRules.ItemCatalog.TryGet(bag.GetSlot(i).ItemId, out ItemCatalogEntry? item) ? item.Code : string.Empty))
            .Should().Be(given ? 1 : 0);
    }

    [Fact]
    public void Reward_ThatPutsItemsInTheBag_MarksTheBagForSaving()
    {
        WorldBossFixture f = new();
        f.Raise();
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);
        f.Player(1UL).IsInventoryDirty = false;

        f.Step();

        Paid(f, 1UL).Should().BeTrue();
        f.Player(1UL).IsInventoryDirty.Should().BeTrue("a reward that is not saved is lost on the next login");
    }

    [Fact]
    public void Reward_ThatAllDropsAtTheFeet_LeavesTheBagUnmarked()
    {
        WorldBossFixture f = new(bagItems: PlayerInventoryLayout.BagLimit);
        f.Raise();
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);
        f.Player(1UL).IsInventoryDirty = false;

        f.Step();

        Paid(f, 1UL).Should().BeTrue();
        f.Player(1UL).IsInventoryDirty.Should().BeFalse("nothing went into the bag");
    }

    [Theory]
    [InlineData("free", "slots[0:104x99 1:104x99 2:104x99 3:104x96 4:484x1] gold 2358 diamonds 0 wallet 1 bag marked ground 0")]
    [InlineData("one", "slots[35:104x99] gold 2358 diamonds 0 wallet 1 bag marked ground 2")]
    [InlineData("full", "slots[] gold 2358 diamonds 0 wallet 1 bag unmarked ground 2")]
    [InlineData("cap", "slots[] gold 0 diamonds 0 wallet 0 bag unmarked ground 0")]
    [InlineData("locked", "slots[] gold 0 diamonds 0 wallet 0 bag unmarked ground 0")]
    public void Reward_Table(string bag, string expected)
    {
        WorldBossFixture f = new(tune: j =>
        {
            j["signatureChance"] = 1f;
            j["rewardHuntingHours"] = 40f;
        });
        f.Raise();
        if (bag == "locked")
        {
            PaymentPicture.Lock(f.World, f.Player(1UL));
        }
        else if (bag == "cap")
        {
            PaymentPicture.FillPurse(f.Player(1UL));
        }
        else if (bag != "free")
        {
            PaymentPicture.LeaveFree(f.Player(1UL), bag == "one" ? 1 : 0);
        }

        PaymentPicture picture = PaymentPicture.Take(f.Player(1UL), f.Sink);

        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);
        f.Step();

        $"{picture.Read()} ground {f.World.LyingLoot.Count}".Should().Be(expected);
    }

    [Fact]
    public void Reward_OfAnAbsentPlayer_ExpiresAfterFiveMinutes()
    {
        WorldBossFixture f = new(players: 2);
        f.Raise();
        f.World.LandBlowOnWorldBoss(2UL, f.BossMaxHealth * 0.2f);
        f.Step(1);
        f.World.LeaveWorld(2UL);
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);
        f.Step();

        f.Clock.Now = f.Clock.Now.AddSeconds(301);
        f.Step();
        f.Enter(2UL);
        f.Step(2 * 30);

        f.Player(2UL).Wallet.Gold.Should().Be(0L);
    }

    [Fact]
    public void TimeOut_SendsTheBossAwayAndPaysNothing()
    {
        WorldBossFixture f = new(tune: j => j["durationSeconds"] = 3);
        f.Raise();
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth * 0.5f);
        Carbon.Simulation.ECS.Entity boss = f.World.WorldBoss.WorldBossEntity;

        f.Step(4 * 30);

        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.Escaped);
        f.World.Simulation.Entities.IsAlive(boss).Should().BeFalse();
        f.Player(1UL).Wallet.Gold.Should().Be(0L);
        f.World.LyingLoot.Count.Should().Be(0);
        f.Notices.Received(1).Notify(1UL, SystemNoticeKind.WorldBossEscaped, AnyArgs());
    }

    [Fact]
    public void Boss_LeavesStructuresAlone_AndIsPulledBackPastItsLeash()
    {
        WorldBossFixture f = new();
        f.Raise();
        int tx = (int)MathF.Floor(f.BossPosition.X / 32f);
        int ty = (int)MathF.Floor(f.BossPosition.Y / 32f);
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) is 1)
                {
                    f.World.Chunks.Buildings.PlaceStructure(tx + dx, ty + dy, TestStructures.Blueprint(StructureKind.WoodWall));
                }
            }
        }

        f.Move(1UL, new Vector2((tx + 4.5f) * 32f, (ty + 0.5f) * 32f));
        f.World.LandBlowOnWorldBoss(1UL, 1f);
        ThreatTable threat = f.World.Simulation.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(f.World.WorldBoss.WorldBossEntity, static () => new ThreatTable());
        threat.AddThreat(f.Player(1UL).Entity, 1_000f);

        f.Step(20 * 30);

        f.Sink.StructureChanges.Should().BeEmpty("the event boss never strikes what players built");

        f.World.LandBlowOnWorldBoss(1UL, 100f);
        float health = f.BossHealth;
        ref Transform2D transform = ref f.World.Simulation.Entities.GetTransform(f.World.WorldBoss.WorldBossEntity);
        transform.Position = f.World.WorldBoss.WorldBossSpot + new Vector2(41f * 32f, 0f);
        f.Step(1);

        Vector2.Distance(f.BossPosition, f.World.WorldBoss.WorldBossSpot).Should().BeLessThan(32f);
        f.BossHealth.Should().Be(health, "being pulled back heals nothing");
    }

    [Theory]
    [InlineData("bleeding")]
    [InlineData("burning")]
    [InlineData("poisoned")]
    public void PercentEffect_CountsFromTheLairBoss_AndNeverPulsesPastItsBlow(string effect)
    {
        WorldBossFixture f = new(players: 30);
        f.Raise();
        for (ulong c = 1; c <= 30; c++)
        {
            f.World.LandBlowOnWorldBoss(c, 1f);
        }

        f.Step(1); // the maximum has grown to the crowd's
        const float Blow = 4f;
        f.World.StrikeWorldBoss(1UL, Blow * 100f); // an earlier, heavier blow must not set the limit
        float unstruck = f.BossHealth;
        f.World.StrikeWorldBoss(1UL, Blow);
        float struck = f.BossHealth;
        float dealt = unstruck - struck;
        f.World.WorldBoss.AfflictWorldBoss(1UL, effect);

        List<float> pulses = [];
        float before = struck;
        for (int tick = 0; tick < 4 * 30; tick++)
        {
            f.Step(1);
            if (f.BossHealth < before)
            {
                pulses.Add(before - f.BossHealth);
            }

            before = f.BossHealth;
        }

        pulses.Should().NotBeEmpty();
        pulses.Should().OnlyContain(taken => MathF.Abs(taken - dealt) < 0.05f, "the last blow sets the limit");
    }

    [Fact]
    public void PercentEffect_IsAShareOfTheLairBoss_NotOfTheGrownMaximum()
    {
        WorldBossFixture f = new(players: 30);
        f.Raise();
        for (ulong c = 1; c <= 30; c++)
        {
            f.World.LandBlowOnWorldBoss(c, 1f);
        }

        f.Step(1);
        f.World.LandBlowOnWorldBoss(1UL, f.World.WorldBoss.WorldBossLairHealth * 0.5f); // no pulse reaches this limit
        float before = f.BossHealth;
        f.World.WorldBoss.AfflictWorldBoss(1UL, "burning");
        while (f.BossHealth >= before)
        {
            f.Step(1);
        }

        (before - f.BossHealth).Should().BeApproximately(f.World.WorldBoss.WorldBossLairHealth * 0.02f, 1f);
    }

    [Fact]
    public void Pulse_AddsDamage_ButIsNoBlowAndJoinsNoScaling()
    {
        WorldBossFixture f = new(players: 2);
        f.Raise();
        f.World.LandBlowOnWorldBoss(1UL, 100f);
        f.Step();
        f.World.WorldBoss.AfflictWorldBoss(2UL, "burning"); // an effect from a character who never landed a blow
        float max = f.BossMaxHealth;
        f.World.LandBlowOnWorldBoss(1UL, 100f);

        f.Step(5 * 30);

        f.LastStatus(2UL).Hits.Should().Be(0);
        f.BossMaxHealth.Should().Be(max);
        f.LastStatus(1UL).Hits.Should().Be(2);
    }

    [Fact]
    public void Building_IsRefusedAroundTheSpot_FromTheAnnouncementToTheEnd()
    {
        WorldBossFixture f = new(traits: CharacterTraits.StarterLoadoutGranted | CharacterTraits.CreativeMode);
        f.At(-600);
        int tx = (int)MathF.Floor(f.World.WorldBoss.WorldBossSpot.X / 32f);
        int ty = (int)MathF.Floor(f.World.WorldBoss.WorldBossSpot.Y / 32f);
        OpStatus Build(int x)
        {
            f.Move(1UL, new Vector2((x + 1.5f) * 32f, (ty + 0.5f) * 32f));
            return f.World.TryPlaceStructure(1UL, x, ty, StructureKind.WoodWall).Status;
        }

        Build(tx + 4).Should().Be(OpStatus.Forbidden, "announced");
        f.At(0);
        Build(tx + 29).Should().Be(OpStatus.Forbidden, "running, 29 tiles out");
        Build(tx + 33).Should().NotBe(OpStatus.Forbidden, "past the radius");
        f.LastStatus().NoBuildTiles.Should().Be(30);
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);
        f.Step();

        Build(tx + 4).Should().Be(OpStatus.Ok, "the fight is over");
    }

    [Fact]
    public void Spot_IsOpenAndOutOfTheLeashesReachOfAnyVillage_AndIsNormallyFound()
    {
        int found = 0;
        ulong[] seeds = [1UL, 7UL, 42UL, 1337UL, 2024UL, 9999UL, 31337UL, 123456UL];
        foreach (ulong seed in seeds)
        {
            WorldBossFixture f = new(seed: seed);
            f.At(-600);
            if (f.World.WorldBoss.WorldBossPhase != WorldBossPhase.Announced)
            {
                output.WriteLine($"seed {seed}: no spot");
                continue;
            }

            found++;
            int tx = (int)MathF.Floor(f.World.WorldBoss.WorldBossSpot.X / 32f);
            int ty = (int)MathF.Floor(f.World.WorldBoss.WorldBossSpot.Y / 32f);
            f.World.Chunks.Generator.Landmarks!.IsNearAny(tx, ty, 40 + 20).Should().BeFalse($"seed {seed}: leash plus village margin");
            for (int dy = -8; dy <= 8; dy++)
            {
                for (int dx = -8; dx <= 8; dx++)
                {
                    if ((dx * dx) + (dy * dy) <= 64)
                    {
                        f.World.Chunks.GetTileAtWorld(tx + dx, ty + dy).IsSolid.Should().BeFalse($"seed {seed}");
                        f.World.Chunks.HasSolidPropAt(tx + dx, ty + dy).Should().BeFalse($"seed {seed}: open ground at {dx},{dy}");
                    }
                }
            }
        }

        output.WriteLine($"spot found for {found} of {seeds.Length} seeds");
        found.Should().BeGreaterThanOrEqualTo(seeds.Length - 1);
    }

    [Fact]
    public void Crowd_OfFiftyAroundTheBoss_AllocatesNothingAndSendsLittle()
    {
        WorldBossFixture f = new(players: 50);
        f.Raise();
        for (ulong c = 1; c <= 50; c++)
        {
            float angle = c * MathF.Tau / 50f;
            f.Move(c, f.BossPosition + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 160f));
            f.World.LandBlowOnWorldBoss(c, 5f);
        }

        f.Protect();
        f.Step(60 * 30);
        f.Sink.WorldBossStatuses.Capacity = 100_000;

        const int Ticks = 300;
        long bytes = 0L;
        Stopwatch watch = Stopwatch.StartNew();
        for (int i = 0; i < Ticks; i++)
        {
            // The recording sink keeps lists; only the world's own bytes are counted.
            f.Sink.WorldBossStatuses.Clear();
            AllocationWindow window = AllocationProbe.Start();
            f.World.WorldBoss.MeasureWorldBossTick();
            bytes += window.Stop(1).Bytes;
            f.Step(1);
        }

        watch.Stop();
        using WorldBossStatus packet = new() { Phase = WorldBossPhase.Active };
        int perSecond = packet.Serialize().Length * 50;
        output.WriteLine($"50 players: {watch.Elapsed.TotalMilliseconds / Ticks:F2} ms/tick, boss step {bytes / (double)Ticks:F1} B/tick, status {perSecond} B/s");
        (bytes / (double)Ticks).Should().BeLessThanOrEqualTo(ServerTickAllocationTests.MaxBytesPerTick);
        perSecond.Should().BeLessThan(5_000);
        (watch.Elapsed.TotalMilliseconds / Ticks).Should().BeLessThan(1000d / 30d, "a tick has 33 ms");
    }

    [Fact]
    public void PaidShare_CountsAsAKillOfTheBossKind_ForTheCodexAndTheContract()
    {
        WorldBossFixture f = new(players: 2);
        f.Raise();
        ushort kind = f.World.WorldBoss.WorldBossArchetype;
        f.World.BountyCoordinator.SetBountyService(new BountyService(
            TestGameplayEntropy.Create(1UL),
            TestGameplayEntropy.Key(1UL),
            new InMemoryBountyStore(),
            new BountyBoardPolicy([kind], [kind], [1], [kind], [362], 362)));
        f.World.LeaveWorld(1UL);
        f.Enter(1UL);
        f.Protect();
        Vector2 feet = f.World.Simulation.Entities.GetTransform(f.Player(1UL).Entity).Position;
        int x = (int)MathF.Floor(feet.X / 32f) + 1;
        int y = (int)MathF.Floor(feet.Y / 32f);
        f.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.BountyBoard);
        const byte Board = 7;
        BountyContractEntry Contract(BountyActionKind action)
        {
            ValueTask<WorldBountyOutcome> pending = f.World.Bounties.SubmitBountyActionAsync(1UL, action, Board, x, y);
            f.Step(2);
            return pending.AsTask().GetAwaiter().GetResult().Entries[Board];
        }

        Contract(BountyActionKind.Accept).TargetId.Should().Be(kind);

        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);
        f.Step(2 * 30);

        f.Player(1UL).Codex.GetKillCount(kind).Should().Be(1U);
        Contract(BountyActionKind.Query).CurrentCount.Should().Be(1);
        f.Player(2UL).Codex.GetKillCount(kind).Should().Be(0U, "no share, no kill");
    }

    private static bool Paid(WorldBossFixture f, ulong connection) => f.Player(connection).Wallet.Gold > 0L;

    private static string[] AnyArgs() => Arg.Any<string[]>();

    [Fact]
    public void Share_CountsForTheWorldBossQuest_OnlyForThoseWhoQualified()
    {
        WorldBossFixture f = new(players: 2);
        f.Raise();
        f.Player(1UL).Quest = QuestWorldFixture.QuestAt("together_boss");
        f.Player(2UL).Quest = QuestWorldFixture.QuestAt("together_boss");
        float max = f.BossMaxHealth;
        f.World.LandBlowOnWorldBoss(2UL, 1f);
        f.World.LandBlowOnWorldBoss(1UL, max);
        f.Step();

        f.Player(1UL).Quest.Progress.Should().Be(1L);
        f.Player(2UL).Quest.Progress.Should().Be(0L);
    }
}
