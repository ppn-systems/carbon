// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Activities.Pets;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Desktop.Hud.Social.Party;
using Carbon.Desktop.Hud.Status;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The HUD cards that can be up together never cover each other, from 1280x720 up.</summary>
public sealed class HudCardOverlapTests
{
    // War (ended, with its renown line), link banner, boss bar or target card, tower or rift with a party, base defence
    // and the three timed banners. Every subset of them is one combination.
    private static readonly TopCard[] s_bossCards =
    [
        new(440f, 116f), new(420f, 30f), new(420f, 34f), new(560f, 58f), new(360f, 196f), new(420f, 64f), new(520f, 66f), new(520f, 64f), new(320f, 58f),
    ];

    private static readonly TopCard s_targetCard = new(376f, 74f);

    [Theory]
    [InlineData(1280, 720, true)]
    [InlineData(1280, 720, false)]
    [InlineData(1920, 1080, true)]
    [InlineData(1920, 1080, false)]
    public void TopCards_RouteBannerAndEnvelope_NeverOverlap(int width, int height, bool minimap)
    {
        RectangleF anchor = minimap ? HudColumnLayout.GetMinimapFrameRect(width) : HudColumnLayout.GetClockRect(width, showMinimap: false);
        RectangleF bannerOwn = MinimapNavigationBanner.GetRect(width, minimap);
        RectangleF clock = HudColumnLayout.GetClockRect(width, minimap);
        HudTopStack stack = new();
        List<string> overlaps = [];

        for (int boss = 0; boss <= 1; boss++)
        {
            for (int shown = 0; shown < 1 << s_bossCards.Length; shown++)
            {
                TopCard[] cards = [.. s_bossCards.Select((card, i) => (shown & (1 << i)) == 0 ? default : i == 3 && boss == 0 ? s_targetCard : card)];
                // The rift panel is the tall one; with it up there is no base defence.
                if (cards[4].Height > 0f && cards[5].Height > 0f)
                {
                    continue;
                }

                // A player in a tower or rift is not on a war field: only the short challenge panel can show there.
                if (cards[4].Height > 0f && cards[0].Height > 0f)
                {
                    cards[0] = new TopCard(440f, 62f);
                }

                stack.Arrange(
                    new TopCards(cards[0], cards[1], cards[2], cards[3], cards[4], cards[5], cards[6], cards[7], cards[8]),
                    bannerOwn.X - (width * 0.5f), height, 0f);
                // A banner that found no room is not drawn.
                for (int i = 6; i <= 8; i++)
                {
                    if (stack.IsHeld((TopBanner)(i - 6)))
                    {
                        cards[i] = default;
                    }
                }

                float[] tops = [HudColumnLayout.TopMargin, stack.Connection, stack.ModSync, stack.Target, stack.Instance, stack.Defence, stack.LevelUp, stack.WorldEvent, stack.Achievement];
                List<RectangleF> rects =
                [
                    MinimapNavigationBanner.GetRect(width, minimap, stack.SideTop),
                    MailIconWidget.Rect(in clock),
                    anchor,
                ];
                rects.AddRange(cards.Select((card, i) => card.Height <= 0f ? default : new RectangleF((width - card.Width) * 0.5f, tops[i], card.Width, card.Height))
                    .Where(static r => r.Height > 0f));

                for (int i = 0; i < rects.Count; i++)
                {
                    // A rift with both the dropped-link banner and the download pill stacks past a 720 canvas; they must still not overlap.
                    if (cards[1].Height <= 0f || cards[2].Height <= 0f || cards[4].Height <= 0f)
                    {
                        rects[i].Bottom.Should().BeLessThan(HudBarLayout.GetVitalsTop(height));
                    }

                    for (int j = i + 1; j < rects.Count; j++)
                    {
                        if (Overlap(rects[i], rects[j]))
                        {
                            overlaps.Add($"{shown:x} boss={boss}: {Text(rects[i])} and {Text(rects[j])}");
                        }
                    }
                }
            }
        }

        overlaps.Should().BeEmpty();
    }

    [Fact]
    public void TopCards_KeepTheirOwnPlace_WhenNothingIsAboveThem()
    {
        HudTopStack stack = new();
        stack.Arrange(new TopCards(default, default, default, s_targetCard, default, default, default, default, default), 248f, 720, 0f);

        stack.Target.Should().Be(HudTopStack.TopMargin);
        stack.SideTop.Should().Be(0f, "the target card does not reach the route banner");
    }

    [Fact]
    public void Toasts_StartUnderTheFootOfTheTopStack()
    {
        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), new HudUiState());
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        hud.Surface.TopStack.Arrange(new TopCards(new TopCard(440f, 116f), new TopCard(420f, 30f), default, s_targetCard, default, default, default, default, default), 248f, 720, 0f);

        float top = hud.Elements.Toasts.Anchor(world, 1280, 720).Top;

        top.Should().Be(hud.Surface.TopStack.Target + s_targetCard.Height + HudColumnLayout.Gap);
    }

    [Fact]
    public void WarCard_BehindAWindow_HoldsNoPlaceAtTheTop()
    {
        HudUiState state = new() { GuildWar = War() };
        HudFrameStepper.WarCardOf(state).Height.Should().BeGreaterThan(0f);

        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), state);
        hud.State.Windows.Open(hud.ForgeWindow);
        HudFrameStepper.WarCardOf(state).Height.Should().Be(0f);

        // The window is closed but still animating out.
        hud.State.Windows.Close(hud.ForgeWindow);
        hud.State.Windows.Transition.Step(true, 1f);
        hud.State.Windows.Transition.Step(false, 0.001f);
        HudFrameStepper.WarCardOf(state).Height.Should().Be(0f);
    }

    private static GuildWarView War() => new(
        GuildWarPhase.Fighting, GuildWarResult.None, "Hắc Long", "HL", Incoming: false, SignedUp: true, Arena: 0, OwnCount: 1, EnemyCount: 1,
        OwnScore: 0, EnemyScore: 0, GuildWarFlagOwner.Neutral, GuildWarFlagOwner.Neutral, GuildWarFlagOwner.Neutral, Renown: 0,
        DateTimeOffset.UnixEpoch, RespawnAt: null, DateTimeOffset.UnixEpoch);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void LeftColumn_WithAFullPartyATargetAndAPet_NeverReachesTheChatBox(int targets)
    {
        RectangleF chat = ChatPanelLayout.GetPanelRect(1280, 720);
        for (int members = 0; members <= SocialLimits.MaxPartyMembers; members++)
        {
            HudLeftColumn column = new();
            column.Arrange(chat.Y, targets, members, pet: true);

            column.Bottom.Should().BeLessThanOrEqualTo(chat.Y - HudLeftColumn.ChatClearance, "{0} targets, {1} members", targets, members);
            List<RectangleF> frames = [PlayerFrameWidget.Rect];
            if (targets > 0)
            {
                frames.Add(PlayerTargetWidget.CardRect(column.TargetTop));
                for (int i = 0; i < targets - 1; i++)
                {
                    frames.Add(PlayerTargetWidget.RowRect(i, column.TargetTop));
                }
            }

            if (members > 0)
            {
                PartyView party = new([.. Enumerable.Range(0, members).Select(static i => new PartyMemberView($"p{i}", true))], 0, 0);
                frames.Add(PartyFrameWidget.Rect(party, column.Party));
            }

            frames.Add(PetFrameWidget.Rect(column.PetTop));
            for (int i = 0; i < frames.Count; i++)
            {
                frames[i].X.Should().Be(HudLeftColumn.X);
                for (int j = 0; j < i; j++)
                {
                    Overlap(frames[i], frames[j]).Should().BeFalse("{0} targets, {1} members: frames {2} and {3}", targets, members, j, i);
                }
            }
        }
    }

    [Fact]
    public void LeftColumn_ShrinksThePartyRows_OnlyWhenTheChatBoxIsNear()
    {
        float chatTop = ChatPanelLayout.GetPanelRect(1280, 720).Y;
        HudLeftColumn column = new();

        column.Arrange(chatTop, targets: 0, members: 2, pet: false);
        column.Party.RowHeight.Should().Be(PartyLayout.FullRow);

        column.Arrange(chatTop, targets: 3, members: 5, pet: true);
        column.Party.RowHeight.Should().Be(PartyLayout.CompactRow);
    }

    [Theory]
    [InlineData(PartyLayout.FullRow)]
    [InlineData(PartyLayout.CompactRow)]
    public void PartyRow_NoBarCrossesAName_OrTheRealm(float rowHeight)
    {
        PartyLayout at = new(66f, rowHeight);
        for (int i = 0; i < SocialLimits.MaxPartyMembers; i++)
        {
            RectangleF row = PartyFrameWidget.RowRect(i, at);
            RectangleF health = PartyFrameWidget.HealthBar(i, at);
            RectangleF mana = PartyFrameWidget.ManaBar(i, at);
            health.Y.Should().BeGreaterThanOrEqualTo(row.Y + 14f, "the name's line is above the bars");
            mana.Y.Should().BeGreaterThanOrEqualTo(health.Bottom);
            mana.Bottom.Should().BeLessThanOrEqualTo(row.Bottom);
            if (!at.IsCompact)
            {
                PartyFrameWidget.RealmTop(i, at).Should().BeGreaterThanOrEqualTo(mana.Bottom);
                (PartyFrameWidget.RealmTop(i, at) + 13f).Should().BeLessThanOrEqualTo(row.Bottom + 1f, "the realm ends in its own row");
            }
        }
    }

    [Fact]
    public void Banners_BehindAWindow_WaitAndHaveTheirFullTimeAfterwards()
    {
        LevelUpBannerWidget levelUp = new();
        levelUp.Show(2, "ash_initiate");
        AchievementBannerWidget achievement = new();
        achievement.Show("first_blood");
        WorldEventBannerWidget worldEvent = new();
        worldEvent.Update(NightEventKind.BloodMoon, NightEventPhase.Active, 1f);
        levelUp.Step(1f);

        levelUp.Step(60f, covered: true);
        achievement.Step(60f, null, covered: true);
        worldEvent.Update(NightEventKind.BloodMoon, NightEventPhase.Active, 60f, covered: true);

        levelUp.Step(LevelUpBannerWidget.ShowSeconds - 0.1f);
        achievement.Step(AchievementBannerWidget.ShowSeconds - 0.1f, null);
        worldEvent.Update(NightEventKind.BloodMoon, NightEventPhase.Active, WorldEventBannerWidget.ShowSeconds - 0.1f);
        levelUp.IsVisible.Should().BeTrue();
        achievement.IsVisible.Should().BeTrue();
        worldEvent.IsVisible.Should().BeTrue();
    }

    private static bool Overlap(RectangleF a, RectangleF b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

    private static string Text(RectangleF r) => $"[{r.X},{r.Y} {r.Width}x{r.Height}]";
}
