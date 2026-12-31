// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Players.Gear;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
using Carbon.Items.Sockets;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-101 D3 to D5: who shares a kill's SM/TN, items and gold.</summary>
public sealed class PartyRewardTests
{
    private const ulong Reward = 1_000UL;

    private static readonly string[] s_names = ["An", "Binh", "Chi", "Dung", "Em"];

    private static ulong Power(PartyFixture game, ulong connection) => game.Game.Player(connection).Power;

    private static ulong Potential(PartyFixture game, ulong connection) => game.Game.Player(connection).Potential;

    [Theory]
    [InlineData(2, 550UL)]
    [InlineData(3, 400UL)]
    [InlineData(4, 325UL)]
    [InlineData(5, 280UL)]
    public async Task Kill_InAParty_SplitsThePoolTimesTheBonusEqually(int size, ulong share)
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync(s_names[..size]);
        ulong[] before = [.. party.Select(c => Power(game, c))];

        game.Kill(party[0], Reward);

        party.Select((c, i) => Power(game, c) - before[i]).Should().AllBeEquivalentTo(share);
        party.Should().OnlyContain(c => Potential(game, c) == share);
        ((ulong)size * share).Should().Be(Reward * (ulong)(9 + size) / 10UL);
    }

    [Fact]
    public async Task Kill_WithTheOnlyOtherMemberAtTheDistanceLimit_PaysExactlyALonePlayer()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong lone = await game.EnterAsync("Alone");
        ulong before = Power(game, lone);
        game.Kill(lone, Reward);
        ulong alone = Power(game, lone) - before;
        ulong[] party = await game.PartyAsync("An", "Binh");
        game.Game.Place(party[1], game.Game.Position(party[0]) + new Vector2(40f * 32f, 0f));
        ulong an = Power(game, party[0]);
        ulong binh = Power(game, party[1]);

        game.Kill(party[0], Reward);

        (Power(game, party[0]) - an).Should().Be(alone);
        Power(game, party[1]).Should().Be(binh);

        game.Game.Place(party[1], game.Game.Position(party[0]) + new Vector2((40f * 32f) - 1f, 0f));
        game.Kill(party[0], Reward);
        (Power(game, party[1]) - binh).Should().Be(550UL, "just inside the range shares");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Kill_ByAMemberWhoIsDeadOrTooFar_PaysTheOthersAsIfTheyWereNotThere(bool dead)
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi");
        Vector2 at = game.Game.Position(party[0]) + (dead ? Vector2.Zero : new Vector2(40f * 32f, 0f));
        game.Game.Player(party[0]).IsDead = dead;
        game.Game.Place(party[1], at);
        game.Game.Place(party[2], at);
        ulong[] before = [.. party.Select(c => Power(game, c))];

        game.Kill(party[0], Reward, at: at);

        party.Select((c, i) => Power(game, c) - before[i]).Should().Equal(0UL, 550UL, 550UL);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Kill_ByAMemberWhoIsDeadOrTooFar_PaysTheOnlyNearOneAlone(bool dead)
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh");
        Vector2 at = game.Game.Position(party[0]) + (dead ? Vector2.Zero : new Vector2(40f * 32f, 0f));
        game.Game.Player(party[0]).IsDead = dead;
        game.Game.Place(party[1], at);
        ulong an = Power(game, party[0]);
        ulong binh = Power(game, party[1]);

        game.Kill(party[0], Reward, at: at);

        Power(game, party[0]).Should().Be(an);
        (Power(game, party[1]) - binh).Should().Be(Reward);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Kill_ByAMemberWhoIsDeadOrTooFar_GivesTheItemDropsToTheOnlyNearOne(bool dead)
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh");
        Vector2 at = game.Game.Position(party[0]) + (dead ? Vector2.Zero : new Vector2(40f * 32f, 0f));
        game.Game.Player(party[0]).IsDead = dead;
        game.Game.Place(party[1], at);

        for (int i = 0; i < 100; i++)
        {
            game.Kill(party[0], Reward, at: at);
        }

        (Guid Owner, CurrencyKind Currency)[] stacks = [.. game.GroundLoot(party[0])];
        stacks.Where(s => s.Currency == 0).Should().NotBeEmpty().And.OnlyContain(s => s.Owner == game.Game.CharacterId(party[1]));
        stacks.Where(s => s.Currency != 0).Should().OnlyContain(s => s.Owner == game.Game.CharacterId(party[0]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Kill_WhenNoMemberQualifies_PaysTheKillerAsALonePlayer(bool dead)
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong lone = await game.EnterAsync("Alone");
        ulong before = Power(game, lone);
        game.Kill(lone, Reward);
        ulong alone = Power(game, lone) - before;
        ulong[] party = await game.PartyAsync("An", "Binh");
        Vector2 at = game.Game.Position(party[0]) + (dead ? Vector2.Zero : new Vector2(40f * 32f, 0f));
        game.Game.Player(party[0]).IsDead = dead;
        game.Game.Player(party[1]).IsDead = true;
        ulong an = Power(game, party[0]);
        ulong binh = Power(game, party[1]);

        game.Kill(party[0], Reward, at: at);

        (Power(game, party[0]) - an).Should().Be(alone);
        Power(game, party[1]).Should().Be(binh);
    }

    [Fact]
    public async Task Kill_SkipsMembersDeadOrInAnotherWorld()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi", "Dung");
        game.Game.Player(party[1]).IsDead = true;
        CharacterRecord away = await game.DisconnectAsync(party[2]);
        await game.Game.Directory.FlushDirtyPersistenceAsync();
        game.Game.Directory.TryEnterWorld(7_000UL, away with { WorldId = "overworld" }).Status.Should().Be(OpStatus.Ok);
        game.Game.WorldOf(7_000UL).WorldId.Should().Be("overworld");
        ulong an = Power(game, party[0]);
        ulong dead = Power(game, party[1]);
        ulong far = Power(game, 7_000UL);

        game.Kill(party[0], Reward);

        (Power(game, party[0]) - an).Should().Be(550UL, "only An and Dung share");
        Power(game, party[1]).Should().Be(dead);
        Power(game, 7_000UL).Should().Be(far);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task ItemDrops_GoToTheNearbyMembersInTurn_AndPilesStayTheKillers(int size)
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync(s_names[..size]);
        for (int i = 0; i < 300; i++)
        {
            game.Kill(party[0], Reward);
        }

        (Guid Owner, CurrencyKind Currency)[] stacks = [.. game.GroundLoot(party[0])];
        int[] owned = [.. party.Select(c => stacks.Count(s => s.Currency == 0 && s.Owner == game.Game.CharacterId(c)))];

        owned.Should().OnlyContain(n => n > 0);
        (owned.Max() - owned.Min()).Should().BeLessThanOrEqualTo(1);
        stacks.Where(s => s.Currency != 0).Should().OnlyContain(s => s.Owner == game.Game.CharacterId(party[0]));
    }

    [Theory]
    [InlineData(1, new long[] { 101L })]
    [InlineData(2, new long[] { 51L, 50L })]
    [InlineData(3, new long[] { 35L, 33L, 33L })]
    [InlineData(4, new long[] { 26L, 25L, 25L, 25L })]
    [InlineData(5, new long[] { 21L, 20L, 20L, 20L, 20L })]
    public async Task GoldPile_IsSplitEvenly_AndThePickerKeepsTheRemainder(int size, long[] parts)
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync(s_names[..size]);
        long[] before = [.. party.Select(c => game.Game.Player(c).Wallet.Gold)];

        game.PickUpGold(party[0], 101L);

        party.Select((c, i) => game.Game.Player(c).Wallet.Gold - before[i]).Should().Equal(parts);
    }

    [Fact]
    public async Task GoldPile_SkipsADeadMember()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi", "Dung");
        game.Game.Player(party[3]).IsDead = true;
        long[] before = [.. party.Select(c => game.Game.Player(c).Wallet.Gold)];

        game.PickUpGold(party[0], 100L);

        party.Select((c, i) => game.Game.Player(c).Wallet.Gold - before[i]).Should().Equal(34L, 33L, 33L, 0L);
    }

    [Fact]
    public async Task Kill_InAParty_RaisesOnlyTheWearersOwnShare_ByTheirGems()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh");
        Wear(game, party[0], (GemStat.PowerGainPercent, 10f), (GemStat.PotentialGainPercent, 20f));
        ulong[] power = [.. party.Select(c => Power(game, c))];
        ulong[] potential = [.. party.Select(c => Potential(game, c))];

        game.Kill(party[0], Reward);

        party.Select((c, i) => Power(game, c) - power[i]).Should().Equal(605UL, 550UL);
        party.Select((c, i) => Potential(game, c) - potential[i]).Should().Equal(660UL, 550UL);
    }

    [Fact]
    public async Task GoldPile_RaisesEachTakersPart_ByTheirOwnPearls()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh");
        Wear(game, party[1], (GemStat.GoldGainPercent, 20f));
        long[] before = [.. party.Select(c => game.Game.Player(c).Wallet.Gold)];

        game.PickUpGold(party[0], 100L);

        party.Select((c, i) => game.Game.Player(c).Wallet.Gold - before[i]).Should().Equal(50L, 60L);
    }

    [Fact]
    public async Task GoldPile_OfALonePlayer_IsRaisedByTheirPearls_AndKeepsWhatIsLeftOfACoin()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong lone = await game.EnterAsync("Alone");
        Wear(game, lone, (GemStat.GoldGainPercent, 3f));
        long before = game.Game.Player(lone).Wallet.Gold;

        for (int i = 0; i < 4; i++)
        {
            game.PickUpGold(lone, 25L);
        }

        (game.Game.Player(lone).Wallet.Gold - before).Should().Be(103L, "3% of a hundred coins, a quarter at a time");
    }

    [Fact]
    public void AWalletWithRoomForTheShareOnly_TakesTheShare_WithoutThePearlsAddition()
    {
        GearGains gains = new();
        GemBonus bonus = default;
        bonus.Add(GemStat.GoldGainPercent, 50f);
        gains.Follow(in bonus);
        Wallet wallet = new(1UL, goldCap: 100L);

        gains.TryCreditGold(wallet, 80L, CurrencyReason.MonsterLoot, 0UL).Should().BeTrue("the pile fits without the pearls");

        wallet.Gold.Should().Be(80L);
        gains.TryCreditGold(wallet, 30L, CurrencyReason.MonsterLoot, 0UL).Should().BeFalse("not even the share fits");
        wallet.Gold.Should().Be(80L);
    }

    private static void Wear(PartyFixture game, ulong connection, params (GemStat Stat, float Percent)[] gains)
    {
        GemBonus bonus = default;
        foreach ((GemStat stat, float percent) in gains)
        {
            bonus.Add(stat, percent);
        }

        game.Game.Player(connection).Gains.Follow(in bonus);
    }
}
