// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Social.Notices;
using Carbon.Creatures.Components;
using Carbon.Economy.Rift;
using Carbon.Items.Rift;
using Carbon.Maps.Rift;
using Carbon.Progression.Achievements;
using Carbon.Progression.Quests;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>Party rifts end to end (ADR-106).</summary>
public sealed class RiftWorldTests
{
    [Fact]
    public async Task Offer_ShowsLevelRulesAndWhoAgreed_AndStartsWhenEveryoneAgrees()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh", "Chi");

        RiftStatusSnapshot offer = await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);

        offer.Phase.Should().Be(RiftPhase.Offer);
        offer.Level.Should().Be(10);
        offer.FirstModifier.Should().NotBe(RiftModifier.None);
        offer.SecondModifier.Should().NotBe(offer.FirstModifier).And.NotBe(RiftModifier.None);
        offer.MemberCount.Should().Be(3);
        offer.AgreedMask.Should().Be(0b001);
        f.LastStatus(party[1]).Member1.Should().Be("Binh");
        f.Notices.Lines.Count(l => l.Kind == SystemNoticeKind.RiftOffered).Should().Be(2);

        (await f.SendAsync(party[1], WorldAsks.Rift.Agree)).AgreedMask.Should().Be(0b011);
        f.WorldOf(party[0]).Should().BeSameAs(f.Town, "one member has not answered");
        await f.SendAsync(party[2], WorldAsks.Rift.Agree);
        f.Step(2);

        party.Should().OnlyContain(h => f.WorldOf(h) == f.Rift);
        f.LastStatus(party[0]).Phase.Should().Be(RiftPhase.Run);
        f.LastStatus(party[0]).Room.Should().Be(1);
        f.Monsters().Should().NotBeEmpty().And.OnlyContain(m => m.Profile.Level == 10);
    }

    [Fact]
    public async Task Offer_WhenTimeRunsOut_StartsWithTheTwoWhoAgreedAndLeavesTheThird()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh", "Chi");
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        await f.SendAsync(party[1], WorldAsks.Rift.Agree);

        f.StepSeconds(RiftWorldFixture.OfferSeconds + 1);

        f.WorldOf(party[0]).Should().BeSameAs(f.Rift);
        f.WorldOf(party[1]).Should().BeSameAs(f.Rift);
        f.WorldOf(party[2]).Should().BeSameAs(f.Town);
        f.LastStatus(party[2]).Phase.Should().Be(RiftPhase.Ended);
    }

    [Theory]
    [InlineData("timeout", RiftEndReason.Cancelled)]
    [InlineData("leader-declines", RiftEndReason.Cancelled)]
    [InlineData("member-declines", RiftEndReason.Cancelled)]
    [InlineData("disbanded", RiftEndReason.PartyDisbanded)]
    public async Task Offer_EndsWithoutARun(string how, RiftEndReason reason)
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);

        switch (how)
        {
            case "leader-declines":
                await f.SendAsync(party[0], WorldAsks.Rift.Decline);
                break;
            case "member-declines":
                await f.SendAsync(party[1], WorldAsks.Rift.Decline);
                break;
            case "disbanded":
                f.Parties.Service.Command(party[0].Connection, PartyVerb.Disband, null);
                f.Step(1);
                break;
            default:
                f.StepSeconds(RiftWorldFixture.OfferSeconds + 1);
                break;
        }

        f.LastStatus(party[1]).Phase.Should().Be(RiftPhase.Ended);
        f.LastStatus(party[1]).EndReason.Should().Be(reason);
        party.Should().OnlyContain(h => f.WorldOf(h) == f.Town);
        (await f.SendAsync(party[1], WorldAsks.Rift.Agree)).Error.Should().Be(RiftError.InvalidRequest);
    }

    [Fact]
    public async Task Rift_IsNotOpenedOrAgreedTo_WhileTheServerCloses()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        f.Directory.Doors.IsClosed = true;

        RiftStatusSnapshot refused = await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        refused.Status.Should().Be(OpStatus.Forbidden);
        refused.Error.Should().Be(RiftError.InvalidRequest);

        f.Directory.Doors.IsClosed = false;
        (await f.SendAsync(party[0], WorldAsks.Rift.Open, 1)).Status.Should().Be(OpStatus.Ok);
        f.Directory.Doors.IsClosed = true;
        (await f.SendAsync(party[1], WorldAsks.Rift.Agree)).Status.Should().Be(OpStatus.Forbidden);
        f.Step(2);
        party.Should().OnlyContain(hero => f.WorldOf(hero) == f.Town);
    }

    [Fact]
    public async Task Offer_AMemberWhoReconnects_HasToAgreeAgain()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh", "Chi");
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        await f.SendAsync(party[1], WorldAsks.Rift.Agree);
        CharacterRecord saved = await f.DisconnectAsync(party[1]);
        Hero back = f.Join("Binh", saved);

        f.LastStatus(back).Phase.Should().Be(RiftPhase.Offer, "the offer follows the new connection");
        (f.LastStatus(back).AgreedMask & 0b010).Should().Be(0);
        f.StepSeconds(RiftWorldFixture.OfferSeconds + 1);
        f.WorldOf(party[0]).Should().BeSameAs(f.Town, "only the leader still agrees");
    }

    [Fact]
    public async Task Offer_AMemberWhoDoesNotLead_OpensNothing()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        (await f.SendAsync(party[1], WorldAsks.Rift.Open, 1)).Error.Should().Be(RiftError.NotLeader);
        f.Move(party[0], new Vector2(0f, 2000f));
        (await f.SendAsync(party[0], WorldAsks.Rift.Open, 1)).Error.Should().Be(RiftError.OutOfRange);
    }

    [Theory]
    [InlineData("decline")]
    [InlineData("leave")]
    [InlineData("new-companion")]
    public async Task HeldPair_IsNotDrawnAgain_ForTenMinutes(string how)
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        RiftStatusSnapshot first = await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        Hero companion = party[1];
        if (how == "leave")
        {
            await f.SendAsync(party[1], WorldAsks.Rift.Agree);
            f.Step(2);
            await f.SendAsync(party[0], WorldAsks.Rift.Leave);
            await f.SendAsync(party[1], WorldAsks.Rift.Leave);
            f.Step(3);
            party.Should().OnlyContain(h => f.WorldOf(h) == f.Town);
            f.StandByKeeper(party[0]);
        }
        else
        {
            await f.SendAsync(party[1], WorldAsks.Rift.Decline);
        }

        if (how == "new-companion")
        {
            f.Parties.Service.Command(party[0].Connection, PartyVerb.Disband, null);
            companion = f.Join("Chi");
            f.Parties.Service.Command(party[0].Connection, PartyVerb.Invite, "Chi");
            f.Notices.Answer(companion.Connection, accept: true);
        }

        for (int i = 0; i < 4; i++)
        {
            f.Time.Now += TimeSpan.FromMinutes(2);
            RiftStatusSnapshot again = await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
            (again.FirstModifier, again.SecondModifier).Should().Be((first.FirstModifier, first.SecondModifier));
            await f.SendAsync(companion, WorldAsks.Rift.Decline);
        }

        f.Time.Now += TimeSpan.FromMinutes(3);
        f.Rift.RiftLedger.TryGetHeld(party[0].Record.Id, [party[0].Record.Id], f.Time.Now, out _, out _, out _).Should().BeFalse("ten minutes have passed");
    }

    [Fact]
    public async Task LevelLimit_AMixedParty_GoesNoHigherThanTheLowestMemberPlusOne()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("High", "Low", "Mid");
        await f.Store.SaveAsync(party[0].Record.Id, new RiftProgressRecord(19, 0, 0));
        await f.Store.SaveAsync(party[1].Record.Id, new RiftProgressRecord(2, 0, 0));
        await f.Store.SaveAsync(party[2].Record.Id, new RiftProgressRecord(3, 0, 0));

        RiftStatusSnapshot offer = await f.SendAsync(party[0], WorldAsks.Rift.Open, 4);

        offer.MaxTier.Should().Be(20);
        (await f.SendAsync(party[1], WorldAsks.Rift.Agree)).Error.Should().Be(RiftError.TierLocked, "tier 4 is above 2 + 1");
        (await f.SendAsync(party[2], WorldAsks.Rift.Agree)).Error.Should().Be(RiftError.None);
        f.StepSeconds(RiftWorldFixture.OfferSeconds + 1);
        f.WorldOf(party[1]).Should().BeSameAs(f.Town);
        f.WorldOf(party[2]).Should().BeSameAs(f.Rift);
        RiftRules.LevelOf(1).Should().Be(10);
        RiftRules.LevelOf(20).Should().Be(100);
    }

    [Fact]
    public async Task Death_RaisesThePlayerInTheRoomAfterTheWait_AndCostsTheClock()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party);
        f.ClearRoom();
        long gold = f.State(party[1]).Wallet.Gold;
        int items = Items(f, party[1]);
        int before = f.LastStatus(party[0]).SecondsLeft;

        f.Kill(party[1]);
        f.Step(1);

        f.State(party[1]).IsDead.Should().BeTrue();
        (await f.Rift.SubmitRespawnAsync(party[1].Connection, Contracts.Entities.Death.RespawnMode.Sanctuary).AsTask().WaitForTickAsync(f)).Status.Should().Be(OpStatus.Forbidden);
        ((int)f.LastStatus(party[0]).SecondsLeft).Should().BeInRange(before - RiftWorldFixture.PenaltySeconds - 2, before - RiftWorldFixture.PenaltySeconds);
        f.LastStatus(party[1]).RespawnSeconds.Should().BeGreaterThan(0);

        f.StepSeconds(RiftWorldFixture.RespawnSeconds + 1);

        f.State(party[1]).IsDead.Should().BeFalse();
        f.Health(party[1]).Current.Should().Be(f.Health(party[1]).Max);
        f.WorldOf(party[1]).Should().BeSameAs(f.Rift);
        RoomOf(f, party[1]).Should().Be((0, 1));
        f.State(party[1]).Wallet.Gold.Should().Be(gold);
        Items(f, party[1]).Should().Be(items);
    }

    [Fact]
    public async Task Reconnect_WhileWaitingToRespawn_DoesNotShortenTheWait()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party);
        f.Kill(party[1]);
        f.Step(1);
        CharacterRecord saved = await f.DisconnectAsync(party[1]);

        Hero back = f.Join("Binh", saved);

        f.State(back).IsDead.Should().BeTrue();
        f.StepSeconds(RiftWorldFixture.RespawnSeconds + 1);
        f.State(back).IsDead.Should().BeFalse();
    }

    [Theory]
    [InlineData("wipe", RiftEndReason.TimedOut)]
    [InlineData("timeout", RiftEndReason.TimedOut)]
    [InlineData("leave", RiftEndReason.Left)]
    [InlineData("disconnect", RiftEndReason.Disconnected)]
    [InlineData("disbanded", RiftEndReason.PartyDisbanded)]
    [InlineData("restart", RiftEndReason.None)]
    public async Task EveryEnd_ReturnsEveryoneOnceToSkyhaven_AliveWithNothingLost(string how, RiftEndReason reason)
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party);
        long[] gold = [.. party.Select(h => f.State(h).Wallet.Gold)];
        int[] items = [.. party.Select(h => Items(f, h))];
        int entries = f.Sink.ZoneTransfers.Count;

        switch (how)
        {
            case "wipe":
                for (int i = 0; i < 20 && f.WorldOf(party[0]) == f.Rift; i++)
                {
                    f.Kill(party[0]);
                    f.Kill(party[1]);
                    f.StepSeconds(RiftWorldFixture.RespawnSeconds + 1);
                }

                break;
            case "timeout":
                f.StepSeconds(RiftWorldFixture.RunSeconds + 1);
                break;
            case "leave":
                await f.SendAsync(party[0], WorldAsks.Rift.Leave);
                await f.SendAsync(party[1], WorldAsks.Rift.Leave);
                f.Step(3);
                break;
            case "disbanded":
                f.Parties.Service.Command(party[0].Connection, PartyVerb.Disband, null);
                f.Step(3);
                break;
            case "disconnect":
                CharacterRecord[] saved = [await f.DisconnectAsync(party[0]), await f.DisconnectAsync(party[1])];
                f.StepSeconds(RiftWorldFixture.ReconnectSeconds + 2);
                party = [f.Join("An", saved[0]), f.Join("Binh", saved[1])];
                break;
            default:
                CharacterRecord[] stored = [await f.DisconnectAsync(party[0]), await f.DisconnectAsync(party[1])];
                f.Restart();
                party = [f.Join("An", stored[0]), f.Join("Binh", stored[1])];
                break;
        }

        f.Step(5);
        party.Should().OnlyContain(h => f.WorldOf(h) == f.Town);
        for (int i = 0; i < party.Length; i++)
        {
            f.State(party[i]).IsDead.Should().BeFalse();
            f.Health(party[i]).Current.Should().BeGreaterThan(0f);
            f.State(party[i]).Wallet.Gold.Should().Be(gold[i]);
            Items(f, party[i]).Should().Be(items[i]);
        }

        if (how is not ("disconnect" or "restart"))
        {
            f.LastStatus(party[0]).EndReason.Should().Be(reason);
            f.Sink.ZoneTransfers.Count.Should().Be(entries + 2, "each member goes back exactly once");
        }

        f.Monsters().Should().BeEmpty("the zone is clear for the next run");
    }

    [Fact]
    public async Task Disconnect_WithinTheGrace_RejoinsTheCurrentRoom()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party);
        CharacterRecord saved = await f.DisconnectAsync(party[1]);
        f.ClearRoom();

        Hero back = f.Join("Binh", saved);
        f.Step(3);

        f.WorldOf(back).Should().BeSameAs(f.Rift);
        RoomOf(f, back).Should().Be((0, 1));
        f.LastStatus(back).Phase.Should().Be(RiftPhase.Run);
        f.LastStatus(back).Room.Should().Be(2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HeldPair_TheLeadersWins_OrElseTheMostRecentlyDrawn(bool leaderHolds)
    {
        using RiftWorldFixture f = new();
        RiftLedger ledger = f.Rift.RiftLedger;
        DateTimeOffset now = f.Time.GetUtcNow();
        Guid leader = Guid.NewGuid();
        Guid older = Guid.NewGuid();
        Guid newer = Guid.NewGuid();
        TimeSpan held = TimeSpan.FromMinutes(10);
        if (leaderHolds)
        {
            ledger.Hold([leader], RiftModifier.Frenzied, RiftModifier.Swift, now.AddMinutes(-3), held);
        }

        ledger.Hold([older], RiftModifier.Withering, RiftModifier.Volatile, now.AddMinutes(-2), held);
        ledger.Hold([newer], RiftModifier.Vampiric, RiftModifier.Fortified, now.AddMinutes(-1), held);

        ledger.TryGetHeld(leader, [leader, older, newer], now, out RiftModifier first, out _, out _).Should().BeTrue();

        first.Should().Be(leaderHolds ? RiftModifier.Frenzied : RiftModifier.Vampiric);
    }

    [Fact]
    public void BeginRift_ForAZoneFreedMeanwhile_DoesNothing()
    {
        using RiftWorldFixture f = new();

        Action begin = () => f.Rift.BeginRift(3, RiftGroup.OfParty(1L), []);

        begin.Should().NotThrow();
    }

    [Fact]
    public async Task Disconnect_WhenTheHeldSeatExpires_TheSurvivorGoesOnAndIsPaid()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party);
        long gold = f.State(party[0]).Wallet.Gold;
        _ = await f.DisconnectAsync(party[1]);
        f.StepSeconds(RiftWorldFixture.ReconnectSeconds + 2);

        f.Time.Now = f.Time.Now.AddSeconds(301); // Past the party's held seat: two-member parties dissolve.
        f.StepSeconds(3);

        f.Parties.Roster.TryGetPartyId(party[0].Record.Id, out _).Should().BeFalse();
        f.WorldOf(party[0]).Should().BeSameAs(f.Rift, "ADR-106 D7: the others go on");
        f.Win();
        f.State(party[0]).Wallet.Gold.Should().BeGreaterThan(gold);
    }

    [Fact]
    public async Task Clear_WhileAMemberIsInsideTheGrace_GivesTheTierThen_AndTheGoldWhenTheyAreBack()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party);
        long gold = f.State(party[1]).Wallet.Gold;
        f.ClearRoom();
        f.ClearRoom();
        f.ClearRoom();
        CharacterRecord saved = await f.DisconnectAsync(party[1]);

        f.ClearRoom();
        f.WorldOf(party[0]).Should().BeSameAs(f.Town, "the run is over");
        (await f.Store.LoadAsync(party[1].Record.Id)).Should().Match<RiftProgressRecord>(r => r.BestTier == 1 && r.Taken == 1);

        Hero back = f.Join("Binh", saved);
        f.Step(3);

        long reward = RiftWorldFixture.Economy.Rift!.GetGold(1, RiftWorldFixture.BonusSecondsLeft);
        f.State(back).Wallet.Gold.Should().Be(gold + reward);
        f.Step(30);
        f.State(back).Wallet.Gold.Should().Be(gold + reward, "once");
    }

    [Fact]
    public async Task Clear_PaysEachMemberOnce_AndALaterLeaveOrKickChangesNothing()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh", "Chi");
        await f.StartAsync(party);
        long[] gold = [.. party.Select(h => f.State(h).Wallet.Gold)];
        f.Parties.Service.Command(party[0].Connection, PartyVerb.Kick, "Chi"); // ADR-106: a run's members are fixed.
        f.Step(2);
        f.WorldOf(party[2]).Should().BeSameAs(f.Rift, "a kick cannot take a member's reward away");

        f.Win();

        RiftTable table = RiftWorldFixture.Economy.Rift!;
        long reward = table.GetGold(1, RiftWorldFixture.BonusSecondsLeft);
        party.Should().OnlyContain(h => f.WorldOf(h) == f.Town);
        for (int i = 0; i < party.Length; i++)
        {
            f.State(party[i]).Wallet.Gold.Should().Be(gold[i] + reward);
            f.LastStatus(party[i]).EndReason.Should().Be(RiftEndReason.Completed);
            f.LastStatus(party[i]).Gold.Should().Be((int)reward);
            (await f.Store.LoadAsync(party[i].Record.Id)).Should().Match<RiftProgressRecord>(r => r.BestTier == 1 && r.Taken == 1);
        }
    }

    [Fact]
    public void Reward_HasTheBonusOnlyWithTimeLeft()
    {
        RiftTable table = RiftWorldFixture.Economy.Rift!;
        long plain = table.GetGold(3, RiftWorldFixture.BonusSecondsLeft - 1);
        table.GetGold(3, RiftWorldFixture.BonusSecondsLeft).Should().Be(plain + (plain / 5));
    }

    [Fact]
    public async Task DailyLimit_StopsAtFive_SurvivesARestart_AndResetsAtMidnightUtc()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.Store.SaveAsync(party[0].Record.Id, new RiftProgressRecord(0, RiftRules.DayOf(f.Time.Now), 4));
        long reward = RiftWorldFixture.Economy.Rift!.GetGold(1, RiftWorldFixture.BonusSecondsLeft);

        async Task<long> WinAsync(Hero[] heroes)
        {
            foreach (Hero hero in heroes)
            {
                f.StandByKeeper(hero);
            }

            await f.StartAsync(heroes).ConfigureAwait(true);
            long before = f.State(heroes[0]).Wallet.Gold;
            f.Win();
            return f.State(heroes[0]).Wallet.Gold - before;
        }

        (await WinAsync(party)).Should().Be(reward, "the fifth of the day");
        (await WinAsync(party)).Should().Be(0L, "the sixth is not paid");
        f.Sink.SystemNotices.Should().Contain(n => n.Kind == SystemNoticeKind.RiftRewardSpent && n.Recipients.Contains(party[0].Connection));

        f.Restart();
        party = f.Party("An2", "Binh2");
        await f.Store.SaveAsync(party[0].Record.Id, new RiftProgressRecord(0, RiftRules.DayOf(f.Time.Now), 5));
        (await WinAsync(party)).Should().Be(0L, "the stored count is read after a restart");

        f.Time.Now = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero);
        (await WinAsync(party)).Should().Be(reward);
    }

    [Fact]
    public void Reward_IsAboutTwentyMinutesOfHuntingAtTheTierLevel()
    {
        RiftTable table = RiftWorldFixture.Economy.Rift!;
        for (int tier = 1; tier <= RiftRules.MaxTier; tier++)
        {
            int level = RiftRules.LevelOf(tier);
            double hunting = RiftWorldFixture.Economy.HunterIncome.GoldPerHour(level, level) / 3d;
            ((double)table.GetGold(tier, 0)).Should().BeInRange(hunting * 0.85d, hunting * 1.15d, $"tier {tier}");
        }
    }

    [Fact]
    public async Task Inside_AKillPaysNothingElse_AndNothingCanBeDroppedOrBuilt()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party);
        ulong power = f.State(party[0]).Power;
        long gold = f.State(party[0]).Wallet.Gold;
        int items = Items(f, party[0]);
        for (int room = 0; room < 3; room++)
        {
            foreach ((Entity entity, ulong netId, _, _) in f.Monsters())
            {
                KillByHand(f, party[0], netId, entity);
            }

            f.StepSeconds(RiftRules.LastBlowSeconds + RiftRules.BreakSeconds + 1);
        }

        f.State(party[0]).Power.Should().Be(power);
        f.State(party[0]).Wallet.Gold.Should().Be(gold);
        Items(f, party[0]).Should().Be(items);
        f.Sink.PlayerDeaths.Should().BeEmpty();
        ushort slot = (ushort)Array.FindIndex(f.State(party[0]).Inventory.Slots.ToArray(), s => !s.IsEmpty);
        (await f.Rift.SubmitDropInventoryItemAsync(party[0].Connection, slot, 1, (ushort)f.State(party[0]).Inventory.GetSlot(slot).ItemId).AsTask().WaitForTickAsync(f))
            .Status.Should().Be(OpStatus.Forbidden);
    }

    [Fact]
    public async Task Inside_NoQuestOrAchievementCounts()
    {
        using RiftWorldFixture f = new();
        AchievementProbe probe = new();
        f.Directory.Shared.Achievements.Set(probe.Ledger);
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party);
        PlayerState state = f.State(party[0]);
        Guid id = state.SourceCharacter.Id;
        int sleep = 0;
        while (QuestCatalog.Embedded[sleep].Kind != QuestGoalKind.Sleep)
        {
            sleep++;
        }

        state.Quest = QuestWorldFixture.QuestAt(sleep);

        WorldProbe.OnAchievementDeed(f.WorldOf(party[0]), state, AchievementDeed.TradeCompleted, 0U, 1U);
        WorldProbe.OnPlayerDeed(f.WorldOf(party[0]), state, PlayerDeed.Sleep, 0U, 1);

        // Pets stay outside (ADR-106 D7): the same rule that hides them also refuses taming.
        state.Pets.TryAdd(101).Should().BeTrue();
        state.Pets.TryChoose(0).Should().BeTrue();
        f.WorldOf(party[0]).StepFixedTick();
        state.Companion.News.Presence.Should().Be(PetPresence.Hidden);
        state.Companion.Body.Record.Should().BeNull();
        state.Quest.Progress.Should().Be(0);
        (await probe.CountAsync(id, AchievementCounter.Trades)).Should().Be(0U);
    }

    [Fact]
    public async Task Clear_IsTheOneThingInsideARiftThatCountsForAQuest()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party);
        f.State(party[0]).Quest = QuestWorldFixture.QuestAt("together_rift_one");
        f.State(party[1]).Quest = QuestWorldFixture.QuestAt("together_rift_five");

        f.Win();

        f.State(party[0]).Quest.Progress.Should().Be(1L);
        f.State(party[1]).Quest.Progress.Should().Be(1L, "the tier reached, out of five");
    }

    [Fact]
    public async Task StoredBestTier_CountsAtOnceWhenTheQuestIsTaken()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        RiftStore store = db.Rift;
        using RiftWorldFixture f = new(store);
        Hero hero = f.Join("An");
        await store.SaveAsync(hero.Record.Id, new RiftProgressRecord(7, 0, 0)).ConfigureAwait(true);
        f.State(hero).Quest = QuestWorldFixture.QuestAt("together_rift_five", accepted: false);

        f.Town.TryAcceptQuest(hero.Connection).Should().Be(OpStatus.Ok);
        await f.Town.QuestBestRead.ConfigureAwait(true);

        f.State(hero).Quest.Progress.Should().Be(5L);
    }

    [Theory]
    [InlineData(RiftModifier.Frenzied)]
    [InlineData(RiftModifier.Fortified)]
    [InlineData(RiftModifier.Swift)]
    [InlineData(RiftModifier.Swarming)]
    [InlineData(RiftModifier.Bodyguards)]
    public async Task Modifier_ChangesTheMonsters(RiftModifier modifier)
    {
        (List<(MonsterComponent Monster, float Health, float Speed)> plain, List<MonsterRank> plainBoss) = await MeasureAsync(RiftModifier.Withering);
        (List<(MonsterComponent Monster, float Health, float Speed)> changed, List<MonsterRank> changedBoss) = await MeasureAsync(modifier);

        switch (modifier)
        {
            case RiftModifier.Frenzied:
                changed.Average(m => m.Monster.Damage).Should().BeApproximately(plain.Average(m => m.Monster.Damage) * RiftRules.FrenziedDamage, 0.5f);
                break;
            case RiftModifier.Fortified:
                changed.Average(m => m.Health).Should().BeApproximately(plain.Average(m => m.Health) * RiftRules.FortifiedHealth, 1f);
                break;
            case RiftModifier.Swift:
                changed.Average(m => m.Speed).Should().BeApproximately(plain.Average(m => m.Speed) * RiftRules.SwiftSpeed, 0.5f);
                break;
            case RiftModifier.Swarming:
                changed.Count.Should().BeGreaterThan(plain.Count);
                break;
            case RiftModifier.Bodyguards:
                changedBoss.Count.Should().Be(plainBoss.Count + RiftRules.Bodyguards);
                break;
            case RiftModifier.None:
            case RiftModifier.Volatile:
            case RiftModifier.ToxicFloor:
            case RiftModifier.Withering:
            case RiftModifier.Regenerating:
            case RiftModifier.Vampiric:
            default:
                throw new ArgumentOutOfRangeException(nameof(modifier));
        }
    }

    [Fact]
    public async Task Monsters_HaveMoreHealthForALargerParty()
    {
        float two = await HealthOfAsync(2);
        float four = await HealthOfAsync(4);

        (four / two).Should().BeApproximately(RiftRules.HealthFor(4) / RiftRules.HealthFor(2), 0.01f);
    }

    [Fact]
    public async Task Monsters_HaveHalfTheHealthOfARunForTwo_ForOne()
    {
        float one = await HealthOfAsync(1);
        float two = await HealthOfAsync(2);

        (one / two).Should().BeApproximately(RiftRules.HealthFor(1) / RiftRules.HealthFor(2), 0.01f);
        (one / two).Should().BeApproximately(0.5f, 0.01f);
    }

    [Fact]
    public async Task Monsters_HitOneAlone_LessHardThanThoseOfARunForTwo()
    {
        float one = await DamageOfAsync(1);
        float two = await DamageOfAsync(2);

        // Whole numbers of damage, rounded on each monster.
        (one / two).Should().BeApproximately(RiftRules.SoloDamage, 0.03f);
    }

    [Fact]
    public async Task Modifier_Volatile_HurtsThoseBesideADyingMonster()
    {
        (RiftWorldFixture f, Hero[] party) = await RunningAsync(RiftModifier.Volatile);
        using RiftWorldFixture scope = f;
        (Entity entity, ulong netId, _, Vector2 position) = f.Monsters()[0];
        f.Move(party[1], position);
        float before = f.Health(party[1]).Current;

        KillByHand(f, party[0], netId, entity);
        f.Step(1);

        f.Health(party[1]).Current.Should().BeApproximately(before - (f.Health(party[1]).Max * RiftRules.ExplosionShare), 1f);
    }

    [Fact]
    public async Task Modifier_ToxicFloor_HurtsThoseStandingInAPool()
    {
        (RiftWorldFixture f, Hero[] party) = await RunningAsync(RiftModifier.ToxicFloor);
        using RiftWorldFixture scope = f;
        foreach ((Entity monster, _, _, _) in f.Monsters().Skip(1))
        {
            f.SimulationOf(party[0]).DespawnEntity(monster);
        }

        (int x, int y) = RiftArenaLayout.GetOrigin(0, 0);
        (float px, float py) = RiftArenaLayout.GetPoolOffset(2);
        Vector2 pool = new((x + px) * 32f, (y + py) * 32f);
        float max = f.Health(party[0]).Max;
        f.SetHealth(party[0], max);
        float lowest = max;
        for (int tick = 0; tick < RiftWorldFixture.TickRate; tick++)
        {
            f.Move(party[0], pool);
            f.Step(1);
            lowest = Math.Min(lowest, f.Health(party[0]).Current);
        }

        lowest.Should().BeLessThanOrEqualTo((max * (1f - RiftRules.PoolShare)) + 1f, "one second in a pool costs its share");
    }

    [Theory]
    [InlineData(RiftModifier.Withering, 0.5f)]
    [InlineData(RiftModifier.Swift, 1f)]
    public async Task Modifier_Withering_HalvesEveryHeal(RiftModifier modifier, float share)
    {
        (RiftWorldFixture f, Hero[] party) = await RunningAsync(modifier);
        using RiftWorldFixture scope = f;
        Vector2 corner = f.Position(party[0]);
        f.SetHealth(party[0], 20f);
        f.Step(1);
        float before = f.Health(party[0]).Current;
        f.Move(party[0], corner);
        f.SetHealth(party[0], before + 30f);
        f.Step(1);

        f.Health(party[0]).Current.Should().BeApproximately(before + (30f * share), 2f);
    }

    [Fact]
    public async Task Modifier_Regenerating_RestoresWoundedMonsters()
    {
        (RiftWorldFixture f, _) = await RunningAsync(RiftModifier.Regenerating);
        using RiftWorldFixture scope = f;
        WorldSimulationOf(f, out Carbon.Simulation.World.WorldSimulation simulation);
        Entity monster = f.Monsters()[0].Entity;
        float max = simulation.Entities.GetHealth(monster).Max;
        simulation.Entities.SetHealth(monster, new Carbon.Simulation.ECS.Components.HealthComponent(max / 2f, max));

        f.StepSeconds(2);

        simulation.Entities.GetHealth(monster).Current.Should().BeApproximately((max / 2f) + (2f * max * RiftRules.RegenShare), max * RiftRules.RegenShare);
    }

    [Fact]
    public async Task Modifier_Vampiric_HealsAMonsterThatHits()
    {
        (RiftWorldFixture f, Hero[] party) = await RunningAsync(RiftModifier.Vampiric);
        using RiftWorldFixture scope = f;
        WorldSimulationOf(f, out Carbon.Simulation.World.WorldSimulation simulation);
        Entity monster = f.Monsters()[0].Entity;
        float max = simulation.Entities.GetHealth(monster).Max;
        simulation.Entities.SetHealth(monster, new Carbon.Simulation.ECS.Components.HealthComponent(max / 2f, max));

        _ = f.Rift.MonsterStrikes.ApplyMonsterHit(monster, f.State(party[0]).Entity, 5f);

        simulation.Entities.GetHealth(monster).Current.Should().BeGreaterThan(max / 2f);
    }

    [Fact]
    public async Task ThirtyTwoRiftsSideBySide_NeverTouch_AndTheThirtyThirdIsRefused()
    {
        using RiftWorldFixture f = new();
        const int Zones = RiftArenaLayout.ZoneCount;
        List<Hero[]> parties = [];
        for (int p = 0; p <= Zones; p++)
        {
            parties.Add([f.Join("A" + p.ToString(CultureInfo.InvariantCulture))]);
            f.Force(parties[p], RiftModifier.Volatile, RiftModifier.Swarming);
            await f.StartAsync(parties[p]);
        }

        Zones.Should().Be(32);
        parties.Take(Zones).SelectMany(p => p).Should().OnlyContain(h => f.WorldOf(h) == f.Rift);
        parties.Take(Zones).Select(p => RoomOf(f, p[0]).Zone).Should().OnlyHaveUniqueItems();
        parties[Zones].Should().OnlyContain(h => f.WorldOf(h) == f.Town);
        f.LastStatus(parties[Zones][0]).EndReason.Should().Be(RiftEndReason.Full);

        // Clearing one zone advances that run alone.
        foreach ((Entity monster, _, _, Vector2 position) in f.Monsters())
        {
            if (RiftArenaLayout.TryGetRoom((int)MathF.Floor(position.X / 32f), (int)MathF.Floor(position.Y / 32f), out int zone, out _) && zone == 3)
            {
                f.SimulationOf(parties[0][0]).DespawnEntity(monster);
            }
        }

        f.StepSeconds(RiftRules.LastBlowSeconds + RiftRules.BreakSeconds + 1);
        for (int p = 0; p < Zones; p++)
        {
            f.LastStatus(parties[p][0]).Room.Should().Be((byte)(RoomOf(f, parties[p][0]).Zone == 3 ? 2 : 1));
        }
    }

    [Fact]
    public async Task Tick_WithThirtyTwoPlayersInEightRifts_AllocatesNothing()
    {
        using RiftWorldFixture f = new();
        for (int p = 0; p < 8; p++)
        {
            string n = p.ToString(CultureInfo.InvariantCulture);
            Hero[] party = f.Party("A" + n, "B" + n, "C" + n, "D" + n);
            f.Force(party, RiftModifier.ToxicFloor, RiftModifier.Withering);
            await f.StartAsync(party);
        }

        Action rift = WorldProbe.RiftStep(f.Rift);
        f.Step(30);

        AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 100, _ => rift());

        window.Bytes.Should().Be(0, $"{window}");
    }

    private static int Items(RiftWorldFixture f, Hero hero) => f.State(hero).Inventory.Slots.ToArray().Sum(s => s.Quantity);

    private static (int Zone, int Room) RoomOf(RiftWorldFixture f, Hero hero)
    {
        Vector2 position = f.Position(hero);
        RiftArenaLayout.TryGetRoom((int)MathF.Floor(position.X / 32f), (int)MathF.Floor(position.Y / 32f), out int zone, out int room).Should().BeTrue();
        return (zone, room);
    }

    private static void WorldSimulationOf(RiftWorldFixture f, out Carbon.Simulation.World.WorldSimulation simulation) => simulation = f.Rift.Simulation;

    private static void KillByHand(RiftWorldFixture f, Hero hero, ulong networkId, Entity monster)
    {
        f.Rift.HitPay.Pay(f.State(hero), networkId, 1000f, true);
        f.Rift.Deaths.Die(monster);
    }

    private static async Task<(RiftWorldFixture, Hero[])> RunningAsync(RiftModifier modifier)
    {
        RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        f.Force(party, modifier, modifier == RiftModifier.Frenzied ? RiftModifier.Swift : RiftModifier.Frenzied);
        await f.StartAsync(party).ConfigureAwait(false);
        return (f, party);
    }

    private static async Task<float> HealthOfAsync(int members) => (await RoomOfAsync(members).ConfigureAwait(false)).Health;

    private static async Task<float> DamageOfAsync(int members) => (await RoomOfAsync(members).ConfigureAwait(false)).Damage;

    // The mean health and damage of the first room's monsters for a party of that many.
    private static async Task<(float Health, float Damage)> RoomOfAsync(int members)
    {
        using RiftWorldFixture f = new();

        // Four always join, so both party sizes start on the same tick and roll the same species.
        Hero[] all = [f.Join("An"), f.Join("Binh"), f.Join("Chi"), f.Join("Dung")];
        Hero[] party = all[..members];
        for (int i = 1; i < members; i++)
        {
            f.Parties.Service.Command(party[0].Connection, PartyVerb.Invite, party[i].Record.Name);
            f.Notices.Answer(party[i].Connection, accept: true);
        }

        f.Step(4 - members);
        f.Force(party, RiftModifier.Withering, RiftModifier.ToxicFloor);
        await f.StartAsync(party).ConfigureAwait(false);
        return (
            f.Monsters().Average(m => f.Rift.Simulation.Entities.GetHealth(m.Entity).Max),
            f.Monsters().Average(m => (float)f.Rift.Simulation.Entities.GetComponent<MonsterComponent>(m.Entity).Damage));
    }

    // The first room's monsters, then the ranks standing in the boss room.
    private static async Task<(List<(MonsterComponent, float, float)>, List<MonsterRank>)> MeasureAsync(RiftModifier modifier)
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        f.Force(party, modifier, RiftModifier.Volatile);
        await f.StartAsync(party).ConfigureAwait(false);
        List<(MonsterComponent, float, float)> first =
        [
            .. f.Monsters().Select(m => (
                f.Rift.Simulation.Entities.GetComponent<MonsterComponent>(m.Entity),
                f.Rift.Simulation.Entities.GetHealth(m.Entity).Max,
                f.Rift.Simulation.Entities.GetComponent<Carbon.AI.Components.AiBrainComponent>(m.Entity).MoveSpeed)),
        ];

        // The same species each time: the roll depends only on the server's key and the tick.
        for (int room = 0; room < 3; room++)
        {
            f.ClearRoom();
        }

        return (first, [.. f.Monsters().Select(m => m.Profile.Rank)]);
    }
}

internal static class RiftTickExtensions
{
    /// <summary>Runs the tick that drains a queued command, then gives its outcome.</summary>
    public static async Task<T> WaitForTickAsync<T>(this Task<T> command, RiftWorldFixture f)
    {
        f.Step(1);
        return await command.ConfigureAwait(false);
    }
}
