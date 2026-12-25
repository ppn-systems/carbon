// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items;
using Carbon.Contracts.Social;
using Carbon.Items.Rift;
using Carbon.Maps.Rift;
using Carbon.Simulation.ECS;
using FluentAssertions;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>The last blow of a room and of a rift is seen: the pause after a room and the farewell after the boss.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class RiftFarewellTests
{
    private const int TickRate = RiftWorldFixture.TickRate;

    private static long Reward => RiftWorldFixture.Economy.Rift!.GetGold(1, RiftWorldFixture.BonusSecondsLeft);

    [Fact]
    public async Task ClearedRoom_KeepsItsMembers_StopsTheClock_AndIsNamedUntilTheNextMonstersStand()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party);
        int seconds = f.LastStatus(party[0]).SecondsLeft;

        f.RemoveMonsters();
        f.Step(2);

        party.Should().OnlyContain(h => RoomOf(f, h) == 0);
        f.LastStatus(party[0]).Room.Should().Be(1);
        f.LastStatus(party[0]).MonstersLeft.Should().Be(0);
        int frozen = f.LastStatus(party[0]).SecondsLeft;
        frozen.Should().BeInRange(seconds - 1, seconds);

        f.Step((RiftRules.LastBlowSeconds * TickRate) - 3);
        party.Should().OnlyContain(h => RoomOf(f, h) == 0);
        f.LastStatus(party[0]).SecondsLeft.Should().Be((ushort)frozen, "the clock stands still");

        f.Step(TickRate / 2);
        party.Should().OnlyContain(h => RoomOf(f, h) == 1, "they moved on");
        f.Monsters().Should().BeEmpty();
        f.LastStatus(party[0]).Room.Should().Be(1, "the cleared room is named until the next monsters stand");
        f.LastStatus(party[0]).MonstersLeft.Should().Be(0);

        f.StepSeconds(RiftRules.BreakSeconds);
        f.Monsters().Should().NotBeEmpty();
        f.LastStatus(party[0]).Room.Should().Be(2);
        ((int)f.LastStatus(party[0]).SecondsLeft).Should().BeInRange(frozen - RiftRules.BreakSeconds - 1, frozen - RiftRules.BreakSeconds);
    }

    [Fact]
    public async Task AfterTheBoss_TheMembersStayPaid_ThenGoHomeWithTheResult()
    {
        using RiftWorldFixture f = new();
        Hero[] party = await BossRoomAsync(f);
        long[] gold = Gold(f, party);

        f.RemoveMonsters();
        f.Step(TickRate);

        for (int i = 0; i < party.Length; i++)
        {
            f.WorldOf(party[i]).Should().BeSameAs(f.Rift);
            RoomOf(f, party[i]).Should().Be(RiftRules.Rooms - 1);
            f.State(party[i]).Wallet.Gold.Should().Be(gold[i] + Reward, "the run is settled at the last kill");
            (await f.Store.LoadAsync(party[i].Record.Id)).Should().Match<RiftProgressRecord>(r => r.BestTier == 1 && r.Taken == 1);
            RiftStatusSnapshot status = f.LastStatus(party[i]);
            status.Phase.Should().Be(RiftPhase.Run);
            status.Room.Should().Be(RiftRules.Rooms);
            status.MonstersLeft.Should().Be(0);
        }

        f.StepSeconds(RiftRules.FarewellSeconds);

        for (int i = 0; i < party.Length; i++)
        {
            AssertHomeWithResult(f, party[i]);
            f.State(party[i]).Wallet.Gold.Should().Be(gold[i] + Reward, "once");
        }
    }

    [Fact]
    public async Task Farewell_AMemberWhoDisconnects_KeepsTheRewardAndIsNotPaidTwice()
    {
        using RiftWorldFixture f = new();
        Hero[] party = await BossRoomAsync(f);
        long gold = f.State(party[1]).Wallet.Gold;
        f.RemoveMonsters();
        f.Step(TickRate);
        f.WorldOf(party[1]).Should().BeSameAs(f.Rift, "the farewell");

        _ = await f.DisconnectAsync(party[1]);
        f.Directory.TryGetPendingCharacterSnapshot(party[1].Record.Id, out CharacterRecord? saved).Should().BeTrue();
        saved!.Gold.Should().Be(gold + Reward);
        f.StepSeconds(RiftRules.FarewellSeconds);
        Hero back = f.Join("Binh", saved);
        f.StepSeconds(1);

        f.WorldOf(back).Should().BeSameAs(f.Town);
        f.State(back).Wallet.Gold.Should().Be(gold + Reward);
        (await f.Store.LoadAsync(party[1].Record.Id)).Taken.Should().Be(1);
        AssertHomeWithResult(f, party[0]);
    }

    [Theory]
    [InlineData("disband")]
    [InlineData("leave")]
    public async Task Farewell_EndsForNobodyEarly_ButForWhoeverLeaves(string how)
    {
        using RiftWorldFixture f = new();
        Hero[] party = await BossRoomAsync(f);
        f.RemoveMonsters();
        f.Step(TickRate);

        if (how == "disband")
        {
            f.Parties.Command(party[0].Connection, PartyAction.Disband, null);
            f.Step(3);
            party.Should().OnlyContain(h => f.WorldOf(h) == f.Rift);
            f.StepSeconds(RiftRules.FarewellSeconds);
            AssertHomeWithResult(f, party[1]);
        }
        else
        {
            _ = await f.SendAsync(party[0], RiftAction.Leave);
            f.Step(2);
            f.WorldOf(party[1]).Should().BeSameAs(f.Rift);
        }

        AssertHomeWithResult(f, party[0]);
    }

    [Fact]
    public async Task Farewell_ARunWhoseClockWouldHaveEnded_IsStillWon()
    {
        using RiftWorldFixture f = new();
        Hero[] party = await BossRoomAsync(f);
        foreach (Hero hero in party)
        {
            f.State(hero).IsGodMode = true;
        }

        while (f.LastStatus(party[0]).SecondsLeft > 2)
        {
            f.Step(TickRate);
        }

        f.RemoveMonsters();
        f.StepSeconds(RiftRules.FarewellSeconds - 1);
        f.WorldOf(party[0]).Should().BeSameAs(f.Rift);
        f.StepSeconds(2);

        AssertHomeWithResult(f, party[0], RiftWorldFixture.Economy.Rift!.GetGold(1, 0));
    }

    [Fact]
    public async Task Farewell_AFallenMemberStandsUpAtOnce_AndNobodyFallsAgain()
    {
        using RiftWorldFixture f = new();
        Hero[] party = await BossRoomAsync(f);
        f.Kill(party[1]);
        f.Step(1);
        f.State(party[1]).IsDead.Should().BeTrue();

        f.RemoveMonsters();
        f.Step(1);

        f.State(party[1]).IsDead.Should().BeFalse();
        f.Health(party[1]).Current.Should().Be(f.Health(party[1]).Max);

        f.Kill(party[0]);
        f.Step(1);
        f.State(party[0]).IsDead.Should().BeFalse("nothing can go wrong any more");
    }

    [Fact]
    public async Task VolatileLastMonster_OfTheRift_HurtsNobody()
    {
        using RiftWorldFixture f = new();
        Hero[] party = await BossRoomAsync(f, RiftModifier.Volatile);
        (Entity last, ulong networkId, _, Vector2 position) = f.Monsters()[0];
        foreach ((Entity other, _, _, _) in f.Monsters().Skip(1))
        {
            f.Rift.Simulation.DespawnEntity(other);
        }

        f.Move(party[1], position);
        f.SetHealth(party[1], f.Health(party[1]).Max);
        PlayerState killer = f.State(party[0]);
        f.Rift.Rewards.OnDamaged(killer, networkId, 1000f, true);
        f.Rift.Rewards.OnKilled(killer, networkId, position);
        f.Rift.Simulation.DespawnEntity(last);
        f.Step(2);

        f.WorldOf(party[1]).Should().BeSameAs(f.Rift);
        f.Health(party[1]).Current.Should().Be(f.Health(party[1]).Max);
        f.LastStatus(party[1]).Room.Should().Be(RiftRules.Rooms);
    }

    private static async Task<Hero[]> BossRoomAsync(RiftWorldFixture f, RiftModifier first = RiftModifier.Frenzied)
    {
        Hero[] party = f.Party("An", "Binh");
        f.Force(party, first, RiftModifier.Fortified);
        await f.StartAsync(party).ConfigureAwait(false);
        for (int room = 0; room < RiftRules.MonsterRooms; room++)
        {
            f.ClearRoom();
        }

        return party;
    }

    private static long[] Gold(RiftWorldFixture f, Hero[] party) => [.. party.Select(h => f.State(h).Wallet.Gold)];

    private static void AssertHomeWithResult(RiftWorldFixture f, Hero hero) => AssertHomeWithResult(f, hero, Reward);

    private static void AssertHomeWithResult(RiftWorldFixture f, Hero hero, long reward)
    {
        f.WorldOf(hero).Should().BeSameAs(f.Town);
        RiftStatusSnapshot ended = f.Statuses(hero).Should().ContainSingle(s => s.Phase == RiftPhase.Ended).Subject;
        ended.EndReason.Should().Be(RiftEndReason.Completed);
        ended.Gold.Should().Be((int)reward);
    }

    private static int RoomOf(RiftWorldFixture f, Hero hero)
    {
        Vector2 position = f.Position(hero);
        RiftArenaLayout.TryGetRoom((int)MathF.Floor(position.X / 32f), (int)MathF.Floor(position.Y / 32f), out _, out int room).Should().BeTrue();
        return room;
    }
}
