// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.World.Bosses;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Networking.Bosses;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client keeps and says of the scheduled world boss (ADR-102 D9).</summary>
[Collection("GameText")]
public sealed class WorldBossClientTests
{
    [Fact]
    public void Status_IsKeptUntilItGoesQuiet()
    {
        Clock clock = new();
        WorldBossSession session = new(species => species == 7 ? "monster.glacial_titan.name" : null, clock);
        using WorldBossStatus pkt = new()
        {
            Phase = WorldBossPhase.Active,
            Species = 7,
            X = 320f,
            Y = -640f,
            TimeLeftMs = 90_000,
            HealthPermille = 450,
            DamagePermille = 12,
            Hits = 4,
            NearSeconds = 30,
            Qualified = true,
        };

        session.OnStatus(pkt);

        WorldBossView view = session.View;
        view.IsOnMap.Should().BeTrue();
        view.NameKey.Should().Be("monster.glacial_titan.name");
        view.Position.Should().Be(new Vector2(320f, -640f));
        view.EndsAt.Should().Be(clock.Now.AddSeconds(90));
        (view.HealthPermille, view.DamagePermille, view.Hits, view.NearSeconds, view.Qualified).Should().Be((450, 12, 4, 30, true));

        clock.Now = clock.Now.AddSeconds(6);
        session.View.IsShown.Should().BeFalse();
    }

    [Fact]
    public void Reset_ForgetsTheTurn()
    {
        WorldBossSession session = new(_ => null);
        using WorldBossStatus pkt = new() { Phase = WorldBossPhase.Announced, TimeLeftMs = 600_000 };
        session.OnStatus(pkt);
        session.View.IsShown.Should().BeTrue();

        session.Reset();

        session.View.IsShown.Should().BeFalse();
    }

    [Fact]
    public void Status_SaysWhereNothingCanBeBuilt()
    {
        WorldBossSession session = new(_ => null);
        using WorldBossStatus pkt = new() { Phase = WorldBossPhase.Announced, X = 3216f, Y = 3216f, NoBuildTiles = 30 };
        session.OnStatus(pkt);

        session.View.ForbidsBuilding(129, 100, 32f).Should().BeTrue("29 tiles out");
        session.View.ForbidsBuilding(130, 100, 32f).Should().BeFalse("30 tiles out");
        (session.View with { Phase = WorldBossPhase.Defeated }).ForbidsBuilding(100, 100, 32f).Should().BeFalse();
    }

    [Theory]
    [InlineData(SystemNoticeKind.WorldBossDefeated)]
    [InlineData(SystemNoticeKind.WorldBossEscaped)]
    [InlineData(SystemNoticeKind.WorldBossAnnounced)]
    public void Notice_NamesTheBossAndWhereItComes(SystemNoticeKind kind)
    {
        ChatLine line = new() { Channel = ChatChannel.System, NoticeKind = kind, Args = ["glacial_titan", "121", "-45", "10"] };

        string text = ChatLineFormatter.FormatNotice(line);

        text.Should().NotContain("{").And.NotContain("world_boss");
        if (kind == SystemNoticeKind.WorldBossAnnounced)
        {
            text.Should().Contain("121").And.Contain("-45").And.Contain("10");
        }
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch.AddDays(1);

        public override DateTimeOffset GetUtcNow() => this.Now;
    }
}
