// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Adventures.Defence;
using Carbon.Contracts.Adventures.Defence.S2C;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Elements.Notices;
using Carbon.Desktop.Networking.Player.Combat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client side of base defence (ADR-096): what the battle display shows and which notices it raises.</summary>
public sealed class DefenceSessionTests
{
    private readonly List<(DefencePhase Phase, int Seconds)> _notices = [];
    private long _now;

    private DefenceSession Session() => new((phase, seconds) => _notices.Add((phase, seconds)), () => _now);

    private static void Push(DefenceSession session, DefencePhase phase, ushort seconds = 0)
    {
        using DefenceChangedEvent status = new()
        {
            Phase = phase,
            Wave = 2,
            WaveCount = 5,
            MonstersLeft = 7,
            PostDurability = 0.425f,
            Seconds = seconds,
        };
        session.OnStatus(status);
    }

    [Fact]
    public void RunningBattle_IsShownWithoutANotice_AndExpiresWhenThePushesStop()
    {
        DefenceSession session = this.Session();

        Push(session, DefencePhase.Active, 33);

        session.View.Should().Be(new DefenceView(DefencePhase.Active, 2, 5, 7, 43, 33));
        _notices.Should().BeEmpty();
        _now += DefenceSession.ActiveStaleMilliseconds;
        session.View.IsVisible.Should().BeFalse("a player who left the battle hears no more of it");
    }

    [Theory]
    [InlineData(DefencePhase.Won)]
    [InlineData(DefencePhase.PostFallen)]
    [InlineData(DefencePhase.Abandoned)]
    [InlineData(DefencePhase.Cancelled)]
    public void Result_IsShownForTenSecondsAndAnnouncedOnce(DefencePhase phase)
    {
        DefenceSession session = this.Session();

        Push(session, phase);

        session.View.Phase.Should().Be(phase);
        _notices.Should().Equal((phase, 0));
        _now += DefenceSession.ResultMilliseconds;
        session.View.IsVisible.Should().BeFalse();
    }

    [Fact]
    public void Refusal_IsANoticeAndLeavesTheRunningBattleOnScreen()
    {
        DefenceSession session = this.Session();
        Push(session, DefencePhase.Active);

        Push(session, DefencePhase.Cooldown, 120);

        session.View.IsActive.Should().BeTrue();
        _notices.Should().Equal((DefencePhase.Cooldown, 120));
    }

    [Fact]
    public void Reset_ForgetsTheBattle()
    {
        DefenceSession session = this.Session();
        Push(session, DefencePhase.Active);

        session.Reset();

        session.View.IsVisible.Should().BeFalse();
    }

    [Fact]
    public void Banner_IsPartOfTheHudAndEveryPhaseHasText()
    {
        HudLists.Of(c => c.MainHud).Should().Contain(typeof(DefenceBannerElement));
        foreach (DefencePhase phase in System.Enum.GetValues<DefencePhase>().Where(p => p != DefencePhase.None))
        {
            DefenceView view = new(phase, 2, 5, 7, 43, 33);
            GameText.Get(DefenceText.NoticeKey(phase)).Should().NotBe(DefenceText.NoticeKey(phase));
            DefenceBannerWidget.Title(view).Should().NotStartWith("defence.");
            DefenceBannerWidget.Detail(view).Should().NotStartWith("defence.");
        }

        DefenceBannerWidget.Title(new DefenceView(DefencePhase.Active, 2, 5, 7, 43, 33)).Should().Contain("2").And.Contain("5");
        DefenceBannerWidget.Detail(new DefenceView(DefencePhase.Active, 2, 5, 7, 43, 33)).Should().Contain("7").And.Contain("43").And.Contain("33");
    }
}
