// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Social.Invitations;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The invitation cards above the minimap: their places, their order and what a click on them meets.</summary>
public sealed class InvitationStackTests
{
    private const int Width = 1280;

    private static readonly DateTimeOffset s_now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public void Arrange_Invitations_TakeAtMostThreePlacesInArrivalOrder_AndTheMinimapMovesDownForThem(int offered)
    {
        InvitationStack stack = new();
        for (int i = offered - 1; i >= 0; i--)
        {
            stack.Offer(Card(InvitationKind.Trade, (ulong)i + 1, seconds: i));
        }

        stack.Arrange(0f);

        int shown = Math.Min(offered, InvitationStack.Capacity);
        stack.Count.Should().Be(shown);
        for (int i = 0; i < shown; i++)
        {
            stack[i].Key.Should().Be((ulong)i + 1, "the oldest stands on top");
        }

        RectangleF minimap = HudColumnLayout.GetMinimapFrameRect(Width, stack.ColumnInset);
        stack.ColumnInset.Should().Be(shown * InvitationLayout.Step);
        for (int i = 0; i < shown; i++)
        {
            RectangleF card = InvitationLayout.Card(Width, i);
            card.Bottom.Should().BeLessThan(minimap.Y, "no card covers the map");
            (card.X, card.Width).Should().Be((minimap.X, minimap.Width));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HitTest_APointOnADrawnCard_MeetsThatCardAndItsButtons(bool own)
    {
        InvitationStack stack = new();
        for (int frame = 0; frame < 2; frame++)
        {
            stack.Offer(Card(InvitationKind.Party, 1UL, seconds: 0));
            stack.Offer(Card(InvitationKind.Duel, 2UL, seconds: 1) with { IsOwn = own });
            stack.Arrange(InvitationStack.EnterSeconds);
        }

        RectangleF drawn = stack.DrawRect(Width, 1, reduceMotion: false);
        RectangleF dismiss = InvitationLayout.Dismiss(in drawn);
        stack.HitTest(Centre(dismiss), Width, out Invitation hit).Should().Be(InvitationHit.Dismiss);
        hit.Key.Should().Be(2UL);

        InvitationHit accept = stack.HitTest(Centre(InvitationLayout.Accept(in drawn)), Width, out _);
        accept.Should().Be(own ? InvitationHit.Card : InvitationHit.Accept, "one's own request has only the take-back button");
        stack.HitTest(new Vector2(drawn.X - 4f, drawn.Y), Width, out _).Should().Be(InvitationHit.None);
    }

    [Fact]
    public void Arrange_OneRunsOutWhileAnotherWaits_ItFadesWithoutAClickAndTheOtherMovesUp()
    {
        InvitationStack stack = new();
        Invitation first = Card(InvitationKind.Trade, 1UL, seconds: 0);
        Invitation second = Card(InvitationKind.Duel, 2UL, seconds: 1);
        stack.Offer(first);
        stack.Offer(second);
        stack.Arrange(1f);

        stack.Offer(second);
        stack.Arrange(InvitationStack.LeaveSeconds / 2f);

        stack.Count.Should().Be(2);
        stack.IsLeaving(0).Should().BeTrue();
        RectangleF leaving = InvitationLayout.Card(Width, 0);
        stack.HitTest(Centre(InvitationLayout.Dismiss(in leaving)), Width, out _).Should().Be(InvitationHit.None);

        stack.Offer(second);
        stack.Arrange(InvitationStack.LeaveSeconds);

        stack.Count.Should().Be(1);
        stack[0].Key.Should().Be(2UL);
    }

    private static Invitation Card(InvitationKind kind, ulong key, int seconds) =>
        new(kind, key, "Ann", IsOwn: false, s_now.AddSeconds(seconds), s_now.AddSeconds(seconds + 20));

    private static Vector2 Centre(RectangleF box) => new(box.X + (box.Width * 0.5f), box.Y + (box.Height * 0.5f));
}
