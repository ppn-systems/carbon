// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.War;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Hud.GuildWars;
using Carbon.Desktop.Hud.Text;
using Carbon.Desktop.Networking.GuildWars;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client's side of guild wars (ADR-097): <c>/war</c>, and what a pushed state does to the screen.</summary>
public sealed class GuildWarClientTests
{
    [Fact]
    public void SlashWar_NamesTheGuildToChallenge()
    {
        ChatCommand command = ChatCommand.Parse("/war ABC", ChatChannel.Nearby, null);

        command.Kind.Should().Be(ChatCommandKind.GuildWar);
        command.TargetName.Should().Be("ABC");
        ChatCommand.Parse("/war", ChatChannel.Nearby, null).Kind.Should().Be(ChatCommandKind.Invalid);
    }

    [Fact]
    public void Status_ShowsTheWar_ARefusalLeavesIt_AndItGoesStaleByItself()
    {
        Clock clock = new();
        GuildWarSession session = new(static () => null, clock);
        using GuildWarStatus fighting = new()
        {
            Phase = GuildWarPhase.Fighting,
            OpponentName = "Wolves",
            OpponentTag = "WLF",
            SignedUp = true,
            OwnScore = 12,
            CentreFlag = GuildWarFlagOwner.Own,
            TimeLeftMs = 60_000U,
            RespawnMs = 4_000U,
        };
        using GuildWarStatus refused = new() { Phase = GuildWarPhase.None, Result = GuildWarResult.Busy };
        using GuildWarStatus won = new() { Phase = GuildWarPhase.Ended, Result = GuildWarResult.Victory, OpponentName = "Wolves", Renown = 20, SignedUp = true };

        session.OnStatus(fighting);
        session.OnStatus(refused);

        GuildWarView view = session.Current!;
        (view.OwnScore, view.CentreFlag, view.OnField).Should().Be((12, GuildWarFlagOwner.Own, true));
        view.RespawnAt.Should().Be(clock.Now.AddSeconds(4));
        session.LastNotice.Result.Should().Be(GuildWarResult.Busy);

        session.OnStatus(won);
        session.LastNotice.Should().Be((GuildWarResult.Victory, "Wolves", 20, clock.Now));
        clock.Now = clock.Now.AddSeconds(GuildWarRules.ResultSeconds);
        session.Current.Should().BeNull("the result leaves the screen");
    }

    [Theory]
    [InlineData(GuildWarPhase.Challenged, false, GuildWarAction.Decline)] // Outgoing: may be withdrawn.
    [InlineData(GuildWarPhase.SignUp, false, GuildWarAction.SignUp)]
    [InlineData(GuildWarPhase.SignUp, true, GuildWarAction.Leave)]
    [InlineData(GuildWarPhase.Fighting, true, GuildWarAction.Leave)]
    [InlineData(GuildWarPhase.Ended, true, GuildWarAction.None)]
    public void Button_FitsThePhase(GuildWarPhase phase, bool signedUp, GuildWarAction expected)
    {
        GuildWarSession session = new(static () => null);
        using GuildWarStatus status = new() { Phase = phase, SignedUp = signedUp };
        session.OnStatus(status);

        GuildWarWidget.ButtonAction(session.Current!).Should().Be(expected);
    }

    [Theory]
    [InlineData(false, "guild_war.withdraw")]
    [InlineData(true, "chat.offer.decline")]
    public void Decline_ReadsAsWithdraw_ToTheChallengers(bool incoming, string expected)
    {
        GuildWarSession session = new(static () => null);
        using GuildWarStatus status = new() { Phase = GuildWarPhase.Challenged, Incoming = incoming };
        session.OnStatus(status);

        GuildWarWidget.ButtonKey(GuildWarAction.Decline, session.Current!).Should().Be(expected);
    }

    [Fact]
    public void Button_OnAChallengeAgainstTheGuild_OffersAcceptAndDecline()
    {
        GuildWarSession session = new(static () => null);
        using GuildWarStatus status = new() { Phase = GuildWarPhase.Challenged, Incoming = true };
        session.OnStatus(status);
        GuildWarView war = session.Current!;

        GuildWarWidget.ButtonAction(war).Should().Be(GuildWarAction.Accept);
        GuildWarWidget.SecondButtonAction(war).Should().Be(GuildWarAction.Decline);
        GuildWarWidget.ButtonRect(1280, war).Right.Should().BeLessThan(GuildWarWidget.SecondButtonRect(1280, war).Left);
        GuildWarWidget.SecondButtonRect(1280, war).Right.Should().BeLessThan(GuildWarWidget.Rect(1280, war).Right);
    }

    [Theory]
    [InlineData(900d, "15:00")]
    [InlineData(2.1d, "0:03")]
    [InlineData(-1d, "0:00")]
    public void Clock_ShowsAWholeFight(double seconds, string shown) => MatchClock.Format(TimeSpan.FromSeconds(seconds)).Should().Be(shown);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 6, 10, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => this.Now;
    }
}
