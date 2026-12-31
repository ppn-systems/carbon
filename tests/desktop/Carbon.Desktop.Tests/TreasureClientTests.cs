// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Adventures.Treasure.S2C;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Gameplay.Treasure;
using Carbon.Desktop.Hud.Activities.Treasure;
using Carbon.Desktop.Networking.Player.Activities;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client's side of a treasure hunt (ADR-088): what it keeps of the pushes and what its clicks ask.</summary>
public sealed class TreasureClientTests
{
    private const int Canvas = 1280;
    private const float Top = 200f;

    private static readonly TreasureView s_hunting = new(TreasureEvent.Circle, 2, 10, 20, 24);

    [Fact]
    public void OnStatus_AnswersOfAHunt_KeepTheCircleAndTellThePlayer()
    {
        List<string> told = [];
        TreasureSession session = new(static () => null, told.Add, static _ => { });

        Apply(session, TreasureEvent.Searching);
        session.View.IsShown.Should().BeTrue();
        session.View.IsHunting.Should().BeFalse();
        Apply(session, TreasureEvent.Circle, 2, 10, 20, 24);
        Apply(session, TreasureEvent.Far);

        session.View.Should().Be(s_hunting with { Event = TreasureEvent.Far });
        told.Should().Equal("treasure.far");
    }

    [Theory]
    [InlineData(TreasureEvent.Found, "treasure.found")]
    [InlineData(TreasureEvent.Abandoned, "treasure.abandoned")]
    [InlineData(TreasureEvent.NoSite, "treasure.no_site")]
    public void OnStatus_TheHuntIsOver_DropsTheCircle(TreasureEvent ending, string key)
    {
        List<string> told = [];
        TreasureSession session = new(static () => null, told.Add, static _ => { });
        Apply(session, TreasureEvent.Circle, 2, 10, 20, 24);

        Apply(session, ending);

        session.View.Should().Be(default(TreasureView));
        told.Should().Equal(key);
    }

    /// <summary>An event that gains no line of its own fails here.</summary>
    [Fact]
    public void KeyOf_EveryEventThatHappens_HasSomethingToSay() =>
        Enum.GetValues<TreasureEvent>().Where(static happened => TreasureEventText.KeyOf(happened) is null).Should().Equal(TreasureEvent.None);

    [Fact]
    public void HandleClick_Dig_AsksOnce()
    {
        TreasureInteraction interaction = new();
        int digs = 0;

        bool used = interaction.HandleClick(Centre(TreasureTrackerWidget.DigRect(Canvas, Top)), Canvas, Top, in s_hunting, DateTimeOffset.UnixEpoch, () => ++digs > 0, Never);

        used.Should().BeTrue();
        digs.Should().Be(1);
    }

    [Theory]
    [InlineData(TreasureEvent.Circle, 1)]
    [InlineData(TreasureEvent.DigCancelled, 1)]
    [InlineData(TreasureEvent.GuardsGone, 1)]
    [InlineData(TreasureEvent.Digging, 0)]
    [InlineData(TreasureEvent.Guarded, 0)]
    public void HandleClick_Dig_AsksOnlyWhenTheServerWouldTakeIt(TreasureEvent last, int asked)
    {
        int sent = 0;
        int acts = 0;
        TreasureSession session = new(() => { sent++; return null; }, static _ => { }, _ => acts++);
        Apply(session, TreasureEvent.Circle, 2, 10, 20, 24);
        Apply(session, last);
        TreasureView hunt = session.View;

        bool used = new TreasureInteraction().HandleClick(
            Centre(TreasureTrackerWidget.DigRect(Canvas, Top)), Canvas, Top, in hunt, DateTimeOffset.UnixEpoch, session.TryDig, Never);

        used.Should().BeTrue("the card keeps the click");
        sent.Should().Be(asked);
        acts.Should().Be(asked);
        hunt.CanDig.Should().Be(asked == 1);
        session.TryGiveUp().Should().BeTrue("giving up is always possible");
    }

    [Theory]
    [InlineData(OpStatus.Conflict, "refusal.forbidden")]
    [InlineData(OpStatus.NotFound, "refusal.forbidden")]
    [InlineData(OpStatus.Forbidden, "refusal.forbidden")]
    [InlineData(OpStatus.RateLimited, "net.rate_limited")]
    [InlineData(OpStatus.Ok, null)]
    public void OnAnswer_ARefusal_IsSaidOnce(OpStatus answer, string? key)
    {
        List<string> told = [];
        TreasureSession session = new(static () => null, told.Add, static _ => { });

        session.OnAnswer(answer);

        string[] expected = key is null ? [] : [key];
        told.Should().Equal(expected);
    }

    [Fact]
    public void HandleClick_GiveUp_NeedsASecondClickInTime()
    {
        TreasureInteraction interaction = new();
        Vector2 button = Centre(TreasureTrackerWidget.GiveUpRect(Canvas, Top));
        int given = 0;
        bool GiveUp() => ++given > 0;
        DateTimeOffset now = DateTimeOffset.UnixEpoch;

        _ = interaction.HandleClick(button, Canvas, Top, in s_hunting, now, Never, GiveUp);
        interaction.IsConfirmingGiveUp(now).Should().BeTrue();
        DateTimeOffset late = now + TreasureInteraction.ConfirmWindow;
        _ = interaction.HandleClick(button, Canvas, Top, in s_hunting, late, Never, GiveUp);
        given.Should().Be(0, "the first click had lapsed");
        _ = interaction.HandleClick(button, Canvas, Top, in s_hunting, late + TimeSpan.FromSeconds(1), Never, GiveUp);

        given.Should().Be(1);
    }

    [Fact]
    public void HandleClick_OutsideTheCardOrWithoutAHunt_IsLeftToTheWorld()
    {
        TreasureInteraction interaction = new();
        TreasureView none = default;

        interaction.HandleClick(new Vector2(5f, 5f), Canvas, Top, in s_hunting, DateTimeOffset.UnixEpoch, Never, Never).Should().BeFalse();
        interaction.HandleClick(Centre(TreasureTrackerWidget.DigRect(Canvas, Top)), Canvas, Top, in none, DateTimeOffset.UnixEpoch, Never, Never).Should().BeFalse();
    }

    private static bool Never() => throw new InvalidOperationException("nothing should be asked");

    private static Vector2 Centre(Carbon.Graphics.Batching.Common.RectangleF box) => box.Center;

    private static void Apply(TreasureSession session, TreasureEvent happened, byte tier = 0, int x = 0, int y = 0, ushort radius = 0)
    {
        using TreasureChangedEvent push = new() { Event = happened, Tier = tier, CentreX = x, CentreY = y, RadiusTiles = radius };
        session.OnStatus(push);
    }
}
