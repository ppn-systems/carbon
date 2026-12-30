// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Combat.Components;
using Carbon.Combat.Statuses;
using Carbon.Combat.War;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Maps.War;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

using F = Carbon.Host.Tests.GuildWarFixture;
using Carbon.Progression.Achievements;

namespace Carbon.Host.Tests;

/// <summary>Scheduled guild wars through the shipped worlds (ADR-097).</summary>
public sealed class GuildWarWorldTests(ITestOutputHelper output)
{
    public enum WayOut
    {
        End,
        Leave,
        Disconnect,
        LeftGuild,
        Disbanded,
        Restart,
    }

    [Theory]
    [OnEachProvider]
    public async Task Challenge_RefusesWhoMayNot(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 2).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 1).ConfigureAwait(true);
        ulong[] c = await f.GuildAsync("CCC", 1).ConfigureAwait(true);
        GuildWarGuild empty = new(Guid.NewGuid(), "Nobody", "NOB");
        f.Roster.Guilds[empty.GuildId] = empty;
        ulong loner = await f.EnterAsync("Loner").ConfigureAwait(true);

        (await f.CommandAsync(a[1], GuildWarAction.Challenge, "BBB").ConfigureAwait(true)).Should().Be(GuildWarResult.NotOfficer);
        (await f.CommandAsync(loner, GuildWarAction.Challenge, "BBB").ConfigureAwait(true)).Should().Be(GuildWarResult.NoGuild);
        (await f.CommandAsync(a[0], GuildWarAction.Challenge, "ZZZ").ConfigureAwait(true)).Should().Be(GuildWarResult.NotFound);
        (await f.CommandAsync(a[0], GuildWarAction.Challenge, "AAA").ConfigureAwait(true)).Should().Be(GuildWarResult.NotFound);
        (await f.CommandAsync(a[0], GuildWarAction.Challenge, "NOB").ConfigureAwait(true)).Should().Be(GuildWarResult.OpponentOffline);
        f.Wars.Should().Be(0);

        (await f.CommandAsync(a[0], GuildWarAction.Challenge, "bbb").ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        f.Last(b[0]).Should().Match<GuildWarStatusSnapshot>(s => s.Phase == GuildWarPhase.Challenged && s.Incoming && s.OpponentTag == "AAA");
        (await f.CommandAsync(a[0], GuildWarAction.Challenge, "CCC").ConfigureAwait(true)).Should().Be(GuildWarResult.Busy);
        (await f.CommandAsync(c[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true)).Should().Be(GuildWarResult.Busy);
        (await f.CommandAsync(a[0], GuildWarAction.Accept).ConfigureAwait(true)).Should().Be(GuildWarResult.NotFound, "only the challenged guild answers");
        (await f.CommandAsync(b[0], GuildWarAction.Decline).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        f.Last(a[0]).Result.Should().Be(GuildWarResult.Declined);
    }

    [Fact]
    public async Task AFighterWhoLeavesAsTheWarDeploys_IsNotWaitedFor()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 4).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 4).ConfigureAwait(true);
        (await f.CommandAsync(a[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        (await f.CommandAsync(b[0], GuildWarAction.Accept).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        foreach (ulong connection in a.Concat(b))
        {
            (await f.CommandAsync(connection, GuildWarAction.SignUp).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        }

        // Asked when the sign-up closes (struck off, then listed) and once more when deploying: gone before the move.
        Guid leaver = f.Roster.Members[a[3]].CharacterId;
        f.Roster.Leaving = (leaver, 3);
        f.StepSeconds(GuildWarRules.SignUpSeconds);
        f.War.Matches[0].War.SignUps.Of(0).Should().Contain(leaver, "they left after the list was struck");

        _ = f.Roster.Guilds.Remove(f.Roster.Members[b[0]].GuildId);
        f.StepSeconds(GuildWarRules.ResultSeconds + 5);

        f.Wars.Should().Be(0, "nobody is on the way, so the ended war does not wait for an arrival");
    }

    [Theory]
    [OnEachProvider]
    public async Task AFifthWar_IsRefused(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        List<ulong[]> guilds = [];
        for (int i = 0; i < 10; i++)
        {
            guilds.Add(await f.GuildAsync($"G{i:00}", 1).ConfigureAwait(true));
        }

        for (int i = 0; i < 4; i++)
        {
            (await f.CommandAsync(guilds[2 * i][0], GuildWarAction.Challenge, f.TagOf(guilds[(2 * i) + 1][0])).ConfigureAwait(true))
                .Should().Be(GuildWarResult.None);
        }

        // Unanswered challenges hold no arena, so a fifth may be sent.
        (await f.CommandAsync(guilds[8][0], GuildWarAction.Challenge, f.TagOf(guilds[9][0])).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        for (int i = 0; i < 4; i++)
        {
            (await f.CommandAsync(guilds[(2 * i) + 1][0], GuildWarAction.Accept).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        }

        guilds.Take(8).Where((_, i) => i % 2 == 0).Select(g => (int)f.Last(g[0]).Arena).Should().BeEquivalentTo([0, 1, 2, 3]);
        (await f.CommandAsync(guilds[9][0], GuildWarAction.Accept).ConfigureAwait(true)).Should().Be(GuildWarResult.NoArena);
        f.Last(guilds[8][0]).Phase.Should().Be(GuildWarPhase.Challenged, "the challenge stays open");
    }

    [Theory]
    [OnEachProvider]
    public async Task AChallengeRefusedForWantOfAnArena_IsAcceptedOnceOneIsFree(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        List<ulong[]> guilds = [];
        for (int i = 0; i < 10; i++)
        {
            guilds.Add(await f.GuildAsync($"G{i:00}", 1).ConfigureAwait(true));
        }

        for (int i = 0; i < 4; i++)
        {
            await f.CommandAsync(guilds[2 * i][0], GuildWarAction.Challenge, f.TagOf(guilds[(2 * i) + 1][0])).ConfigureAwait(true);
            await f.CommandAsync(guilds[(2 * i) + 1][0], GuildWarAction.Accept).ConfigureAwait(true);
        }

        f.StepSeconds(60);
        await f.CommandAsync(guilds[8][0], GuildWarAction.Challenge, f.TagOf(guilds[9][0])).ConfigureAwait(true);
        (await f.CommandAsync(guilds[9][0], GuildWarAction.Accept).ConfigureAwait(true)).Should().Be(GuildWarResult.NoArena);

        // The four end for want of fighters; the later challenge is still open.
        f.StepSeconds(GuildWarRules.SignUpSeconds - 60 + GuildWarRules.ResultSeconds + 1);

        (await f.CommandAsync(guilds[9][0], GuildWarAction.Accept).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
    }

    [Theory]
    [OnEachProvider]
    public async Task SignUp_NeedsADayInTheGuild_TakesTenAtMost_AndTheBiggerSideOneMore(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 11).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 4).ConfigureAwait(true);
        GuildWarMember young = f.Roster.Members[b[3]];
        f.Roster.Members[b[3]] = young with { JoinedUnixSeconds = f.Time.GetUtcNow().ToUnixTimeSeconds() - 3600 };
        await f.CommandAsync(a[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
        await f.CommandAsync(b[0], GuildWarAction.Accept).ConfigureAwait(true);

        for (int i = 0; i < 10; i++)
        {
            (await f.CommandAsync(a[i], GuildWarAction.SignUp).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        }

        (await f.CommandAsync(a[10], GuildWarAction.SignUp).ConfigureAwait(true)).Should().Be(GuildWarResult.TeamFull);
        (await f.CommandAsync(b[3], GuildWarAction.SignUp).ConfigureAwait(true)).Should().Be(GuildWarResult.TooNew);
        foreach (ulong connection in b.Take(3))
        {
            await f.CommandAsync(connection, GuildWarAction.SignUp).ConfigureAwait(true);
        }

        f.StepSeconds(GuildWarRules.SignUpSeconds);
        f.StepSeconds(GuildWarRules.DeploySeconds + 1);

        a.Count(f.OnField).Should().Be(4, "three against ten is fought three against four");
        b.Count(f.OnField).Should().Be(3);
        f.Last(a[0]).Phase.Should().Be(GuildWarPhase.Fighting);
    }

    [Theory]
    [OnEachProvider]
    public async Task FewerThanThreeOnASide_EndsTheWar_AndMovesNobody(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 2).ConfigureAwait(true);
        await f.CommandAsync(a[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
        await f.CommandAsync(b[0], GuildWarAction.Accept).ConfigureAwait(true);
        foreach (ulong connection in a.Concat(b))
        {
            await f.CommandAsync(connection, GuildWarAction.SignUp).ConfigureAwait(true);
        }

        f.StepSeconds(GuildWarRules.SignUpSeconds);

        f.Last(a[0]).Result.Should().Be(GuildWarResult.NotEnough);
        a.Concat(b).Should().NotContain(c => f.OnField(c));
    }

    [Theory]
    [OnEachProvider]
    public async Task PlayersWhoTradeOrAreDead_AreNotTakenToTheWar(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 5).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.CommandAsync(a[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
        await f.CommandAsync(b[0], GuildWarAction.Accept).ConfigureAwait(true);
        foreach (ulong connection in a.Concat(b))
        {
            await f.CommandAsync(connection, GuildWarAction.SignUp).ConfigureAwait(true);
        }

        ulong outsider = await f.EnterAsync("Trader").ConfigureAwait(true);
        _ = f.Town.PlayerTrades.RequestLocked(a[3], f.Player(outsider).Session.PlayerNetworkId);
        f.Player(a[4]).IsDead = true;
        f.StepSeconds(GuildWarRules.SignUpSeconds);
        f.StepSeconds(GuildWarRules.DeploySeconds + 1);

        a.Count(f.OnField).Should().Be(3);
        f.OnField(a[3]).Should().BeFalse("they are trading");
        f.OnField(a[4]).Should().BeFalse("they are dead");
    }

    [Theory]
    [OnEachProvider]
    public async Task SignUpsBeyondTheBusy_TakeTheirPlace_AndWhoIsLeftOutIsToldOnce(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 6).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.CommandAsync(a[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
        await f.CommandAsync(b[0], GuildWarAction.Accept).ConfigureAwait(true);
        foreach (ulong connection in a.Concat(b))
        {
            await f.CommandAsync(connection, GuildWarAction.SignUp).ConfigureAwait(true);
        }

        f.Player(a[1]).IsDead = true;
        f.StepSeconds(GuildWarRules.SignUpSeconds);
        f.StepSeconds(GuildWarRules.DeploySeconds + 1);

        a.Where(f.OnField).Should().Equal(a[0], a[2], a[3], a[4]);
        b.Count(f.OnField).Should().Be(3);
        Notices(f, a[1]).Should().Equal(GuildWarResult.Busy);
        Notices(f, a[5]).Should().Equal(GuildWarResult.TeamFull);
        Notices(f, a[0]).Should().BeEmpty();
    }

    [Theory]
    [OnEachProvider]
    public async Task AFighterTrimmedAtTheStart_IsToldOnce(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 5).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 4).ConfigureAwait(true);
        await f.CommandAsync(a[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
        await f.CommandAsync(b[0], GuildWarAction.Accept).ConfigureAwait(true);
        foreach (ulong connection in a.Concat(b))
        {
            await f.CommandAsync(connection, GuildWarAction.SignUp).ConfigureAwait(true);
        }

        f.StepSeconds(GuildWarRules.SignUpSeconds);
        a.Count(f.OnField).Should().Be(5);
        (await f.CommandAsync(b[3], GuildWarAction.Leave).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        f.StepSeconds(GuildWarRules.DeploySeconds + 1);

        a.Count(f.OnField).Should().Be(4);
        a.SelectMany(c => Notices(f, c)).Should().Equal(GuildWarResult.TeamFull);
    }

    [Theory]
    [OnEachProvider]
    public async Task ASideThatLeaves_LosesAfterThirtySeconds_HoweverFarAhead(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        AchievementProbe achievements = new();
        f.Field.Shared.Achievements.Set(achievements.Ledger);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        f.Down(b[0]);
        f.Down(b[1]);
        foreach (ulong connection in a)
        {
            await f.CommandAsync(connection, GuildWarAction.Leave).ConfigureAwait(true);
        }

        f.StepSeconds(GuildWarRules.ForfeitSeconds - 1);
        f.Last(b[0]).Phase.Should().Be(GuildWarPhase.Fighting);
        f.StepSeconds(2);

        GuildWarStatusSnapshot result = f.Last(b[0]);
        result.Result.Should().Be(GuildWarResult.Victory);
        result.OwnScore.Should().BeLessThan(result.EnemyScore, "the side that left was ahead");
        result.Renown.Should().Be(GuildWarRules.WinRenown);
        f.Last(a[0]).Result.Should().Be(GuildWarResult.Defeat);
        f.Last(a[0]).Renown.Should().Be(GuildWarRules.LossRenown);
        (await achievements.CountAsync(f.CharacterId(b[0]), AchievementCounter.WarWins).ConfigureAwait(true)).Should().Be(1U);
    }

    [Theory]
    [OnEachProvider]
    public async Task WhenTheClockRunsOutOnAnEmptySide_TheSideThatIsThereWins(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        f.Down(b[0]);
        f.StepSeconds(GuildWarRules.FightSeconds - 10);
        foreach (ulong connection in a)
        {
            await f.CommandAsync(connection, GuildWarAction.Leave).ConfigureAwait(true);
        }

        f.StepSeconds(12);

        f.Last(b[0]).Result.Should().Be(GuildWarResult.Victory);
    }

    [Theory]
    [OnEachProvider]
    public async Task ADroppedFighterWhoReturns_StopsTheCountdown(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        f.Down(a[0]);
        foreach (ulong connection in a)
        {
            f.Directory.LeaveWorld(connection).Should().BeTrue();
        }

        await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.StepSeconds(2);
        f.Directory.TryEnterWorld(a[0], await f.SavedAsync(a[0]).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        f.StepSeconds(2);

        f.OnField(a[0]).Should().BeTrue();
        f.Last(a[0]).RespawnMs.Should().BePositive("reconnecting does not shorten the wait");
        f.StepSeconds(GuildWarRules.ForfeitSeconds * 2);
        f.Last(b[0]).Phase.Should().Be(GuildWarPhase.Fighting);

        // The next time the side empties it has the whole grace again.
        await f.CommandAsync(a[0], GuildWarAction.Leave).ConfigureAwait(true);
        f.StepSeconds(GuildWarRules.ForfeitSeconds - 1);
        f.Last(b[0]).Phase.Should().Be(GuildWarPhase.Fighting);
        f.StepSeconds(2);
        f.Last(b[0]).Result.Should().Be(GuildWarResult.Victory);
    }

    [Theory]
    [OnEachProvider]
    public async Task AFighterWhoCameBackBeforeTheSideEmptied_IsNotPulledIn(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 4).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        GuildWarMember member = f.Roster.Members[a[0]];
        f.Directory.LeaveWorld(a[0]).Should().BeTrue();
        _ = f.Roster.Members.Remove(a[0]); // Offline: the roster knows only who is online.
        await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.StepSeconds(2);
        f.Directory.TryEnterWorld(a[0], await f.SavedAsync(a[0]).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        f.Roster.Members[a[0]] = member;
        f.StepSeconds(2);

        foreach (ulong connection in a.Skip(1))
        {
            await f.CommandAsync(connection, GuildWarAction.Leave).ConfigureAwait(true);
        }

        f.StepSeconds(GuildWarRules.ForfeitSeconds + 2);

        f.WorldOf(a[0]).Should().BeSameAs(f.Town);
        f.Last(b[0]).Result.Should().Be(GuildWarResult.Victory);
    }

    [Theory]
    [OnEachProvider]
    public async Task DecliningAnOldChallengeLine_DoesNotWithdrawTheGuildsOwnChallenge(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        PartyFixture.FakeNotices notices = new();
        f.Directory.Shared.Notices.Set(notices);
        ulong[] a = await f.GuildAsync("AAA", 1).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 1).ConfigureAwait(true);
        ulong[] c = await f.GuildAsync("CCC", 1).ConfigureAwait(true);
        await f.CommandAsync(a[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
        await f.CommandAsync(a[0], GuildWarAction.Decline).ConfigureAwait(true);
        (await f.CommandAsync(b[0], GuildWarAction.Challenge, "CCC").ConfigureAwait(true)).Should().Be(GuildWarResult.None);

        notices.Answer(b[0], accept: false);
        f.Step(2);

        f.Last(c[0]).Phase.Should().Be(GuildWarPhase.Challenged);
    }

    [Theory]
    [OnEachProvider]
    public async Task WhatAFighterCast_EndsWhenTheyLeaveTheField(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        StatusEffectBuffer burning = f.Field.Simulation.Entities.GetAttachmentStore<StatusEffectBuffer>()
            .GetOrAdd(f.Player(b[0]).Entity, static () => new StatusEffectBuffer());
        _ = burning.ApplyOrRefresh(new ActiveStatusEffect(
            900U,
            StatusStacking.Stack,
            1,
            new StatusEffectValues(
                1, CrowdControlMask.None, new StatusModifiers(1f, 1f, 1f, 1f, 1f), new StatusPulse(0.1f, 30U, Lethal: true, IsPercentMaxHealth: true), false, default),
            new StatusOrigin(f.Player(a[0]).Entity, StatusSource.None, 0, 0f),
            new StatusTimer(300U, 0U, 30U)));
        f.Step(31);
        f.Health(b[0]).Current.Should().BeLessThan(f.Health(b[0]).Max, "the control: it burns while its caster is there");

        await f.CommandAsync(a[0], GuildWarAction.Leave).ConfigureAwait(true);
        f.Step(2);
        f.OnField(a[0]).Should().BeFalse();
        float left = f.Health(b[0]).Current;
        f.StepSeconds(6);

        f.Health(b[0]).Current.Should().BeGreaterThanOrEqualTo(left);
        burning.TryGet(900U, out _).Should().BeFalse();
    }

    [Theory]
    [OnEachProvider(GuildWarResult.Declined)]
    [OnEachProvider(GuildWarResult.Expired)]
    [OnEachProvider(GuildWarResult.Cancelled)]
    public async Task AChallengeThatCameToNothing_CoolsThePairForTenMinutes(DatabaseProvider provider, GuildWarResult end)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 2).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 1).ConfigureAwait(true);
        ulong[] c = await f.GuildAsync("CCC", 1).ConfigureAwait(true);
        (await f.CommandAsync(a[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        if (end == GuildWarResult.Declined)
        {
            await f.CommandAsync(b[0], GuildWarAction.Decline).ConfigureAwait(true);
        }
        else if (end == GuildWarResult.Expired)
        {
            f.StepSeconds(GuildWarRules.ChallengeSeconds);
        }
        else
        {
            (await f.CommandAsync(a[1], GuildWarAction.Decline).ConfigureAwait(true)).Should().Be(GuildWarResult.NotOfficer);
            (await f.CommandAsync(a[0], GuildWarAction.Decline).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        }

        f.Last(b[0]).Result.Should().Be(end);
        f.Time.Now = f.Time.Now.AddSeconds(GuildWarRules.ChallengeCooldownSeconds - 1);
        (await f.CommandAsync(a[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true)).Should().Be(GuildWarResult.Busy);
        (await f.CommandAsync(b[0], GuildWarAction.Challenge, "AAA").ConfigureAwait(true)).Should().Be(GuildWarResult.Busy);
        (await f.CommandAsync(c[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true)).Should().Be(GuildWarResult.None, "only that pair waits");
        await f.CommandAsync(c[0], GuildWarAction.Decline).ConfigureAwait(true);
        f.Time.Now = f.Time.Now.AddSeconds(1);
        (await f.CommandAsync(a[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true)).Should().Be(GuildWarResult.None);
    }

    private static IEnumerable<GuildWarResult> Notices(F f, ulong connection) => f.Sink.GuildWarStatuses
        .Where(s => s.ConnectionId == connection && s.Status.Phase == GuildWarPhase.None)
        .Select(s => s.Status.Result);

    [Theory]
    [OnEachProvider]
    public async Task APlayerInATowerRun_IsNotTakenToTheWar(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 4).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.CommandAsync(a[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
        await f.CommandAsync(b[0], GuildWarAction.Accept).ConfigureAwait(true);
        foreach (ulong connection in a.Concat(b))
        {
            await f.CommandAsync(connection, GuildWarAction.SignUp).ConfigureAwait(true);
        }

        // Beside the Tower Keeper of Skyhaven.
        f.Place(a[3], new Vector2(-7.5f * 32f, -4.5f * 32f));
        f.Step(1);
        TowerStatusSnapshot run = await f.Directory.SubmitTowerCommandAsync(a[3], WorldAsks.Tower.Enter, f.TowerKeeperNetworkId, 1).ConfigureAwait(true);
        run.Status.Should().Be(OpStatus.Ok, run.Error.ToString());
        f.StepSeconds(GuildWarRules.SignUpSeconds);
        f.StepSeconds(GuildWarRules.DeploySeconds + 1);

        a.Count(f.OnField).Should().Be(3);
        f.WorldOf(a[3]).WorldId.Should().Be("tower");
    }

    [Theory]
    [OnEachProvider]
    public async Task Challenge_AndFight_RunOutOfTime(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.CommandAsync(a[0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
        f.StepSeconds(GuildWarRules.ChallengeSeconds - 1);
        f.Last(a[0]).Phase.Should().Be(GuildWarPhase.Challenged);
        f.StepSeconds(1);
        f.Last(a[0]).Result.Should().Be(GuildWarResult.Expired);
        f.StepSeconds(GuildWarRules.ResultSeconds + 1);
        f.Time.Now = f.Time.Now.AddSeconds(GuildWarRules.ChallengeCooldownSeconds);

        await f.StartWarAsync(a, b).ConfigureAwait(true);
        f.StepSeconds(GuildWarRules.FightSeconds - Carbon.Combat.FairFightRules.WarProtectionSeconds - 3);
        f.Last(a[0]).Phase.Should().Be(GuildWarPhase.Fighting);
        f.StepSeconds(3);

        f.Last(a[0]).Result.Should().Be(GuildWarResult.Draw, "nothing was scored");
        f.Roster.Renown.Values.Should().Equal(GuildWarRules.LossRenown, GuildWarRules.LossRenown);
    }

    [Theory]
    [OnEachProvider]
    public async Task Flags_AndDowns_Score_AndSixHundredEndsTheWar(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        AchievementProbe achievements = new();
        f.Field.Shared.Achievements.Set(achievements.Ledger);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        int arena = f.Last(a[0]).Arena;
        Vector2 centre = F.Centre(WarfieldLayout.GetFlagTile(arena, 0));

        f.Place(a[0], centre);
        f.StepSeconds(GuildWarRules.CaptureSeconds + 1);
        f.Last(a[1]).CentreFlag.Should().Be(GuildWarFlagOwner.Own);
        f.Last(b[1]).CentreFlag.Should().Be(GuildWarFlagOwner.Enemy);
        f.StepSeconds(GuildWarRules.FlagPointSeconds);
        f.Last(a[0]).OwnScore.Should().BeGreaterThanOrEqualTo(1);
        f.Last(b[0]).EnemyScore.Should().Be(f.Last(a[0]).OwnScore);

        f.Place(a[0], F.Centre(WarfieldLayout.GetCampTile(arena, 0)));
        int before = f.Last(a[0]).OwnScore;
        f.Down(b[0]);
        f.Step(1);
        f.Last(b[0]).RespawnMs.Should().BeInRange(9_000U, 10_000U);
        f.Last(a[0]).OwnScore.Should().BeInRange((ushort)(before + 5), (ushort)(before + 6));
        f.Down(b[0]);
        f.Step(1);
        f.Last(a[0]).OwnScore.Should().BeLessThan((ushort)(before + 10), "a downed fighter is not downed again");
        f.StepSeconds(GuildWarRules.RespawnSeconds);
        f.Last(b[0]).RespawnMs.Should().Be(0U);
        Vector2.Distance(f.Position(b[0]), F.Centre(WarfieldLayout.GetCampTile(arena, 1))).Should().BeLessThan(32f);
        f.Health(b[0]).Current.Should().Be(f.Health(b[0]).Max);

        WinBySixHundred(f, b);

        f.Last(a[0]).Result.Should().Be(GuildWarResult.Victory);
        f.Last(b[0]).Result.Should().Be(GuildWarResult.Defeat);
        f.Last(a[0]).OwnScore.Should().BeGreaterThanOrEqualTo(GuildWarRules.TargetScore);
        f.Last(a[0]).Renown.Should().Be(GuildWarRules.WinRenown);
        f.Last(b[0]).Renown.Should().Be(GuildWarRules.LossRenown);
        (await achievements.CountAsync(f.CharacterId(a[0]), AchievementCounter.WarWins).ConfigureAwait(true)).Should().Be(1U);
        (await achievements.CountAsync(f.CharacterId(b[0]), AchievementCounter.WarWins).ConfigureAwait(true)).Should().Be(0U);
    }

    [Fact]
    public async Task Lifesteal_OnAFighter_HealsOnlyFromTheHealthTheBlowTook()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        Vector2 spot = F.Centre(WarfieldLayout.GetFlagTile(f.Last(a[0]).Arena, 1));
        f.Place(a[0], spot);
        f.Place(b[0], spot + new Vector2(-30f, 0f));
        EnchantProfile thirst = default;
        thirst.Add(EnchantEffect.LifestealPercent, 50f);
        f.Player(a[0]).SetEnchants(in thirst);
        f.SetHealth(a[0], 50f);
        f.SetHealth(b[0], 1f);

        // At 1 HP the finishing blow takes nothing, so it gives nothing back; a second of regeneration is far less.
        _ = f.Field.EnqueueAttackInput(a[0], 0UL, f.Position(b[0]), 0);
        f.Step(1);

        f.Last(b[0]).RespawnMs.Should().BePositive("the blow landed");
        f.Health(a[0]).Current.Should().BeInRange(50f, 50.15f);
    }

    [Theory]
    [OnEachProvider]
    public async Task Blows_ReachOnlyTheOtherSide_AndNobodyDiesOrPaysOrGains(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        int arena = f.Last(a[0]).Arena;
        Vector2 spot = F.Centre(WarfieldLayout.GetFlagTile(arena, 1));
        f.Place(a[0], spot);
        f.Place(a[1], spot + new Vector2(30f, 0f));
        f.Place(b[0], spot + new Vector2(-30f, 0f));
        ItemSlot[] bag = Bag(f, a[0]);
        (ulong power, ulong potential, long gold) = (f.Player(a[0]).Power, f.Player(a[0]).Potential, f.Player(a[0]).Wallet.Gold);
        float friend = f.Health(a[1]).Current;

        Swing(f, a[0], f.Position(a[1]), F.TickRate);
        f.Health(a[1]).Current.Should().Be(friend, "a teammate is not hit");

        float enemy = f.Health(b[0]).Current;
        Swing(f, a[0], f.Position(b[0]), F.TickRate);
        float dealt = enemy - f.Health(b[0]).Current;
        dealt.Should().BeInRange(0.1f, f.Health(b[0]).Max * 0.6f, "the other side is hit, at the duel's share of the damage");

        f.SetHealth(b[0], 0.5f);
        for (int i = 0; i < 10 * F.TickRate && f.Last(b[0]).RespawnMs == 0U; i++)
        {
            f.Place(b[0], spot + new Vector2(-30f, 0f));
            _ = f.Field.EnqueueAttackInput(a[0], 0UL, f.Position(b[0]), 0);
            f.Step(1);
        }

        f.Last(b[0]).RespawnMs.Should().BePositive("the finishing blow downs them");
        f.Player(b[0]).IsDead.Should().BeFalse();
        f.Sink.Deaths.Should().BeEmpty();
        f.Last(a[0]).OwnScore.Should().BeGreaterThanOrEqualTo(5);

        _ = f.Field.EnqueueAttackInput(a[0], 0UL, spot, 1);
        f.Step(2);
        Bag(f, a[0]).Should().Equal(bag, "nothing wears and the potion cannot be drunk");
        (f.Player(a[0]).Power, f.Player(a[0]).Potential, f.Player(a[0]).Wallet.Gold).Should().Be((power, potential, gold));
    }

    [Theory]
    [OnEachProvider]
    public async Task ShotsStillInTheAir_WhenTheWarEnds_HurtNobody(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        int arena = f.Last(a[0]).Arena;
        Vector2 spot = F.Centre(WarfieldLayout.GetFlagTile(arena, 1));
        f.Place(a[0], spot);
        f.Place(b[0], spot + new Vector2(150f, 0f));
        uint bout = f.Player(a[0]).Bout!.BoutId;

        float before = f.Health(b[0]).Current;
        Shoot();
        f.Step(20);
        f.Health(b[0]).Current.Should().BeLessThan(before, "the control: the same shot hits during the fight");

        f.StepSeconds(GuildWarRules.FightSeconds);
        f.Last(a[0]).Phase.Should().Be(GuildWarPhase.Ended);
        f.Place(a[0], spot);
        f.Place(b[0], spot + new Vector2(150f, 0f));
        f.SetHealth(b[0], before);
        Shoot();
        f.Step(20);
        f.Health(b[0]).Current.Should().Be(before);

        void Shoot() => _ = f.Field.Projectiles.Spawn(
            f.Player(a[0]).Session.PlayerNetworkId, a[0], fromPlayer: true, shooter: spot, spot, new Vector2(300f, 0f), 1, 40f, false, 40U, boutId: bout);
    }

    [Theory]
    [OnEachProvider(WayOut.End)]
    [OnEachProvider(WayOut.Leave)]
    [OnEachProvider(WayOut.Disconnect)]
    [OnEachProvider(WayOut.LeftGuild)]
    [OnEachProvider(WayOut.Disbanded)]
    [OnEachProvider(WayOut.Restart)]
    public async Task EveryWayOut_PutsThePlayerBackAsTheyWere(DatabaseProvider provider, WayOut way)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 4).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        ulong who = a[1];
        Vector2 home = f.Position(who) + new Vector2(48f, 0f);
        f.Place(who, home);
        f.SetHealth(who, f.Health(who).Max * 0.6f);
        f.Player(who).CurrentMana = 7f;
        ItemSlot[] bag = Bag(f, who);
        float health = f.Health(who).Current;
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        f.OnField(who).Should().BeTrue();
        f.Health(who).Current.Should().Be(f.Health(who).Max, "everyone starts rested");
        f.SetHealth(who, 2f);
        f.Player(who).CurrentMana = 1f;
        f.Player(who).IsPersistenceDirty = true;
        await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        AssertSavedAsBefore(await f.SavedAsync(who).ConfigureAwait(true), home, health);

        switch (way)
        {
            case WayOut.End:
                f.StepSeconds(GuildWarRules.FightSeconds + GuildWarRules.ResultSeconds);
                break;
            case WayOut.Leave:
                (await f.CommandAsync(who, GuildWarAction.Leave).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
                break;
            case WayOut.Disconnect:
                f.Directory.LeaveWorld(who).Should().BeTrue();
                await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
                AssertSavedAsBefore(await f.SavedAsync(who).ConfigureAwait(true), home, health);
                return;
            case WayOut.LeftGuild:
                _ = f.Roster.Members.Remove(who);
                f.StepSeconds(2);
                break;
            case WayOut.Disbanded:
                _ = f.Roster.Guilds.Remove(f.Roster.Members[who].GuildId);
                f.StepSeconds(GuildWarRules.ResultSeconds + 3);
                break;
            case WayOut.Restart:
            default:
                await f.RestartAsync().ConfigureAwait(true);
                CharacterRecord saved = await f.SavedAsync(who).ConfigureAwait(true);
                AssertSavedAsBefore(saved, home, health);
                f.Directory.TryEnterWorld(who, saved);
                f.Wars.Should().Be(0);
                break;
        }

        f.StepSeconds(6);
        f.WorldOf(who).Should().BeSameAs(f.Town);
        f.Position(who).Should().Be(home);
        f.Health(who).Current.Should().BeApproximately(health, 3f);
        f.Player(who).CurrentMana.Should().BeApproximately(7f, 3f);
        f.Player(who).Bout.Should().BeNull();
        Bag(f, who).Should().Equal(bag);
    }

    [Theory]
    [OnEachProvider]
    public async Task DailyLimits_HoldAcrossARestart_AndStartAgainAfterMidnight(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        List<ulong[]> others = [];
        foreach (string tag in new[] { "BBB", "CCC", "DDD", "EEE" })
        {
            others.Add(await f.GuildAsync(tag, 3).ConfigureAwait(true));
        }

        (await FightAsync(f, a, others[0]).ConfigureAwait(true)).Should().Be(20);
        (await FightAsync(f, a, others[0]).ConfigureAwait(true)).Should().Be(0, "once a day against the same guild");
        (await FightAsync(f, a, others[1]).ConfigureAwait(true)).Should().Be(20);
        (await FightAsync(f, a, others[2]).ConfigureAwait(true)).Should().Be(20);
        (await FightAsync(f, a, others[3]).ConfigureAwait(true)).Should().Be(0, "three scoring wars a day");

        await f.RestartAsync().ConfigureAwait(true);
        foreach (ulong connection in a.Concat(others[1]))
        {
            f.Directory.TryEnterWorld(connection, await f.SavedAsync(connection).ConfigureAwait(true));
        }

        (await FightAsync(f, a, others[1]).ConfigureAwait(true)).Should().Be(0, "the day's results are read back at boot");
        f.Time.Now = f.Time.Now.AddDays(1);
        (await FightAsync(f, a, others[1]).ConfigureAwait(true)).Should().Be(20);
    }

    [Theory]
    [OnEachProvider]
    public async Task ACancelledWar_CountsForNothing(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        f.Down(b[0]);
        foreach (ulong connection in a.Concat(b))
        {
            (await f.CommandAsync(connection, GuildWarAction.Leave).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        }

        f.StepSeconds(GuildWarRules.ResultSeconds + 3);

        f.Wars.Should().Be(0);
        f.Roster.Renown.Should().BeEmpty();
        (await f.Results.LoadResultsSinceAsync(0L).ConfigureAwait(true)).Should().BeEmpty();
    }

    [Theory]
    [OnEachProvider]
    public async Task TwoWarsSideBySide_NeverTouchEachOther(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        ulong[] c = await f.GuildAsync("CCC", 3).ConfigureAwait(true);
        ulong[] d = await f.GuildAsync("DDD", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        await f.StartWarAsync(c, d).ConfigureAwait(true);
        f.Last(c[0]).Arena.Should().NotBe(f.Last(a[0]).Arena);

        f.Down(b[0]);
        f.Step(F.TickRate);
        f.Last(a[0]).OwnScore.Should().Be(5);
        f.Last(c[0]).OwnScore.Should().Be(0);
        f.Last(d[0]).OwnScore.Should().Be(0);

        Vector2 spot = f.Position(c[0]);
        f.Place(a[0], spot + new Vector2(20f, 0f));
        float theirs = f.Health(c[0]).Current;
        Swing(f, a[0], spot, F.TickRate);
        f.Health(c[0]).Current.Should().Be(theirs, "a fighter of another war is not an opponent");

        foreach (ulong connection in a.Concat(b))
        {
            await f.CommandAsync(connection, GuildWarAction.Leave).ConfigureAwait(true);
        }

        f.StepSeconds(GuildWarRules.ResultSeconds + 3);
        f.Wars.Should().Be(1);
        f.Last(c[0]).Phase.Should().Be(GuildWarPhase.Fighting);
        c.Concat(d).Should().OnlyContain(x => f.OnField(x));
    }

    [Theory]
    [OnEachProvider]
    public async Task TickWithTwentyFighters_AllocatesNothingInSteadyState(DatabaseProvider provider)
    {
        using F f = await F.CreateAsync(provider, new TestSinks()).ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 10).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 10).ConfigureAwait(true);
        // What the battlefield's tick costs with nobody on it, whatever the worlds do by themselves.
        AllocationResult empty = AllocationProbe.Measure(600, warmupIterations: 300, _ => f.Field.StepFixedTick());
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        a.Concat(b).Should().OnlyContain(x => f.OnField(x));
        f.StepSeconds(5);
        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 300, _ => f.Field.StepFixedTick());
        output.WriteLine(window.ToString());

        f.Wars.Should().Be(1, "the war ran through the window");
        a.Concat(b).Should().OnlyContain(x => f.OnField(x));
        window.BytesPerIteration.Should().BeLessThanOrEqualTo(empty.BytesPerIteration + ServerTickAllocationTests.MaxBytesPerTick);
    }

    [Fact]
    public async Task AWar_IsNotDeclaredAcceptedOrJoined_WhileTheServerCloses()
    {
        using GuildWarFixture f = await GuildWarFixture.CreateAsync().ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);

        f.Field.Doors.IsClosed = true;
        (await f.CommandAsync(a[0], GuildWarAction.Challenge, f.TagOf(b[0])).ConfigureAwait(true)).Should().Be(GuildWarResult.Busy);
        f.Wars.Should().Be(0);

        f.Field.Doors.IsClosed = false;
        (await f.CommandAsync(a[0], GuildWarAction.Challenge, f.TagOf(b[0])).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        f.Field.Doors.IsClosed = true;
        (await f.CommandAsync(b[0], GuildWarAction.Accept).ConfigureAwait(true)).Should().Be(GuildWarResult.Busy);

        f.Field.Doors.IsClosed = false;
        (await f.CommandAsync(b[0], GuildWarAction.Accept).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        f.Field.Doors.IsClosed = true;
        (await f.CommandAsync(a[0], GuildWarAction.SignUp).ConfigureAwait(true)).Should().Be(GuildWarResult.Busy);
    }

    [Fact]
    public async Task AWar_ThatBeginsWhileTheServerCloses_MovesNobodyOntoTheField()
    {
        using GuildWarFixture f = await GuildWarFixture.CreateAsync().ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        _ = await f.CommandAsync(a[0], GuildWarAction.Challenge, f.TagOf(b[0])).ConfigureAwait(true);
        _ = await f.CommandAsync(b[0], GuildWarAction.Accept).ConfigureAwait(true);
        foreach (ulong connection in a.Concat(b))
        {
            (await f.CommandAsync(connection, GuildWarAction.SignUp).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        }

        f.Directory.Doors.IsClosed = true;
        f.StepSeconds(GuildWarRules.SignUpSeconds);
        f.StepSeconds(GuildWarRules.DeploySeconds + 1);

        a.Concat(b).Should().OnlyContain(connection => !f.OnField(connection));
    }

    [Fact]
    public async Task ARequestStillWaitingAtShutdown_IsAnswered()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 1).ConfigureAwait(true);
        Task<WorldMutationOutcome> waiting = f.Directory.SubmitGuildWarCommandAsync(a[0], GuildWarAction.SignUp, string.Empty).AsTask();

        f.Directory.FailPendingCommands();

        (await Eventually.CompletesAsync(waiting, "the queued world command is answered").ConfigureAwait(true)).Status.Should().Be(OpStatus.Conflict);
    }

    private static ItemSlot[] Bag(F f, ulong connection)
    {
        InventoryContainer bag = f.Player(connection).Inventory;
        return [.. Enumerable.Range(0, bag.Capacity).Select(bag.GetSlot)];
    }

    private static void Swing(F f, ulong connection, Vector2 aim, int ticks)
    {
        Vector2 from = f.Position(connection);
        for (int i = 0; i < ticks; i++)
        {
            f.Place(connection, from);
            f.Player(connection).CurrentStamina = f.Player(connection).Stats.MaxStamina;
            _ = f.Field.EnqueueAttackInput(connection, 0UL, aim, 0);
            f.Step(1);
        }
    }

    private static void AssertSavedAsBefore(CharacterRecord saved, Vector2 home, float health)
    {
        saved.WorldId.Should().Be("skyhaven");
        new Vector2(saved.PositionX, saved.PositionY).Should().Be(home);
        saved.CurrentHealth.Should().BeApproximately(health, 3f);
        saved.CurrentMana.Should().BeApproximately(7f, 3f);
        saved.StatusEffects.Should().BeNullOrEmpty();
    }

    // Downs the other side's fighters each time they stand, until the score decides.
    private static void WinBySixHundred(F f, ulong[] losers)
    {
        for (int i = 0; i < 60 && f.Last(losers[0]).Phase == GuildWarPhase.Fighting; i++)
        {
            foreach (ulong loser in losers)
            {
                if (f.OnField(loser) && f.Last(loser).Phase == GuildWarPhase.Fighting)
                {
                    f.Down(loser);
                }
            }

            f.StepSeconds(GuildWarRules.RespawnSeconds + 1);
        }
    }

    // One whole war won by the first guild; returns the renown it was given.
    private static async Task<int> FightAsync(F f, ulong[] winners, ulong[] losers)
    {
        await f.StartWarAsync(winners, losers).ConfigureAwait(true);
        WinBySixHundred(f, losers);
        int renown = f.Last(winners[0]).Renown;
        f.Last(winners[0]).Result.Should().Be(GuildWarResult.Victory);
        f.StepSeconds(GuildWarRules.ResultSeconds + 3);
        f.Wars.Should().Be(0);
        winners.Concat(losers).Should().NotContain(x => f.OnField(x));
        return renown;
    }
}
