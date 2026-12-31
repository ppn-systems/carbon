// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Bosses;
using Carbon.Desktop.Hud.Activities.Bounties;
using Carbon.Desktop.Hud.Activities.Quests;
using Carbon.Desktop.Hud.Activities.Treasure;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Progression.Achievements;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Where the toasts go: never over a card of the right-hand column or a top-centre banner.</summary>
[Collection("GameText")]
public sealed class ToastPlacementTests
{
    private static readonly string[] s_eventPhases = ["warning", "active", "ended"];

    [Theory]
    [InlineData(1280, 720, true)]
    [InlineData(1280, 720, false)]
    [InlineData(1920, 1080, true)]
    [InlineData(1920, 1080, false)]
    public void FiveToasts_WithEveryCardShown_CoverNoCardAndNoColumnPanel(int width, int height, bool showMinimap)
    {
        using HudOverlayRenderer hud = Hud(new HudUiState(), showMinimap);

        (float right, float top) = hud.Elements.Toasts.Anchor(QuietWorld.For<IWorldReadModel>(), width, height);
        using BitmapFont font = Bake();
        ToastFeedWidget feed = TallestFeed(font);

        List<RectangleF> column = [HudColumnLayout.GetClockRect(width, showMinimap), MailIconWidget.Rect(HudColumnLayout.GetClockRect(width, showMinimap))];
        if (showMinimap)
        {
            column.Add(HudColumnLayout.GetMinimapFrameRect(width));
        }

        column.Add(HudColumnLayout.GetStatusStripRect(width, showMinimap, rows: 2));
        float cardTop = HudColumnLayout.GetStackBottom(width, showMinimap, statusRows: 2) + HudColumnLayout.Gap;
        column.Add(TreasureTrackerWidget.Rect(width, cardTop));
        cardTop += TreasureTrackerWidget.Height + HudColumnLayout.Gap;
        column.Add(WorldBossWidget.Rect(width, cardTop, WorldBossPhase.Active));
        cardTop += WorldBossWidget.HeightOf(WorldBossPhase.Active) + HudColumnLayout.Gap;
        column.Add(QuestTrackerWidget.Rect(width, cardTop));
        cardTop += QuestTrackerWidget.MaxHeight + HudColumnLayout.Gap;
        for (int row = 0; row < 3; row++)
        {
            column.Add(BountyTrackerWidget.Rect(width, cardTop + (row * (BountyTrackerWidget.CardHeight + HudColumnLayout.Gap))));
        }

        for (int i = 0; i < ToastFeedWidget.MaxToasts; i++)
        {
            RectangleF toast = feed.Box(i, right, top);
            toast.X.Should().BeGreaterThanOrEqualTo(0f);
            toast.Bottom.Should().BeLessThan(height);
            foreach (RectangleF panel in column)
            {
                toast.Intersects(panel).Should().BeFalse("toast {0} must not lie on {1}", i, panel);
                toast.Right.Should().BeLessThanOrEqualTo(panel.X, "a taller stack must not reach it either");
            }
        }
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void FiveToasts_WhileAWorldEventAndAnAchievementShow_StartUnderThem(int width, int height)
    {
        string previous = GameText.Current.Language;
        _ = GameText.Current.SetLanguage("vi");
        try
        {
            using BitmapFont font = Bake();
            using HudOverlayRenderer hud = Hud(new HudUiState(), showMinimap: true);
            IWorldReadModel world = QuietWorld.For<IWorldReadModel>();

            RectangleF eventBox = LongestWorldEventBox(font, width);
            hud.Elements.WorldEvent.Show(NightEventKind.BloodMoon, NightEventPhase.Active);
            AssertToastsClear(hud, world, width, height, eventBox);

            (RectangleF achievementBox, string id) = LongestAchievementBox(font, width);
            hud.Elements.Achievement.Show(id, hold: true);
            AssertToastsClear(hud, world, width, height, eventBox, achievementBox);
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    [Fact]
    public void FiveToasts_WithNoBanner_KeepTheirPlace()
    {
        using HudOverlayRenderer hud = Hud(new HudUiState(), showMinimap: true);

        hud.Elements.Toasts.Anchor(QuietWorld.For<IWorldReadModel>(), 1280, 720).Top.Should().Be(HudColumnLayout.ToastBesideCardsTop);
    }

    [Fact]
    public void OverAWindow_TheColumnIsHiddenAndTheToastsKeepTheCorner()
    {
        using HudOverlayRenderer hud = Hud(new HudUiState(), showMinimap: true);
        hud.State.Windows.Open(hud.SkillMasterWindow);

        (float right, float top) = hud.Elements.Toasts.Anchor(QuietWorld.For<IWorldReadModel>(), 1280, 720);

        right.Should().Be(1280f - HudColumnLayout.EdgeMargin);
        top.Should().Be(HudColumnLayout.GetToastTop(1280, showMinimap: true, statusRows: 0));
    }

    // The plate over a catch hangs over the hero, who stands in the middle of the screen, and the longest one the game can
    // say (any species, its class, perfect and record, in either language) is wider than the room left of the column.
    // So while a catch is held up the toasts start under that middle line, where no plate reaches.
    [Theory]
    [InlineData(1280, 720, true)]
    [InlineData(1280, 720, false)]
    [InlineData(960, 540, true)]
    [InlineData(960, 540, false)]
    public void WhileACatchIsHeldUp_TheToastsStartInTheLowerHalf_AndGoBackAfter(int width, int height, bool showMinimap)
    {
        using HudOverlayRenderer hud = Hud(new HudUiState(), showMinimap);
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.IsReady.Returns(true);
        world.Fishing.View.Returns(new FishingView(FishingPhase.Caught, 0, 0, 534));
        (float Right, float Top) resting = hud.Elements.Toasts.Anchor(world, width, height);

        hud.Elements.Toasts.Age(world, world, world, world.Pets, 1f / 60f);
        (float right, float top) = hud.Elements.Toasts.Anchor(world, width, height);
        hud.Elements.Toasts.Age(world, world, world, world.Pets, 5f);

        top.Should().BeGreaterThanOrEqualTo(height * 0.5f);
        right.Should().Be(width - HudColumnLayout.EdgeMargin);
        hud.Elements.Toasts.Anchor(world, width, height).Should().Be(resting, "the plate is gone");
    }

    private static void AssertToastsClear(HudOverlayRenderer hud, IWorldReadModel world, int width, int height, params RectangleF[] banners)
    {
        (float right, float top) = hud.Elements.Toasts.Anchor(world, width, height);
        using BitmapFont font = Bake();
        ToastFeedWidget feed = TallestFeed(font);
        for (int i = 0; i < ToastFeedWidget.MaxToasts; i++)
        {
            RectangleF toast = feed.Box(i, right, top);
            toast.Bottom.Should().BeLessThan(height);
            foreach (RectangleF banner in banners)
            {
                toast.Intersects(banner).Should().BeFalse("toast {0} must not lie on {1}", i, banner);
            }
        }
    }

    // Five toasts of two lines each: the most the stack can take.
    private static ToastFeedWidget TallestFeed(BitmapFont font)
    {
        ToastFeedWidget feed = new();
        for (int i = 0; i < ToastFeedWidget.MaxToasts; i++)
        {
            feed.Push($"{i} {string.Join(' ', Enumerable.Repeat("notice", 16))}");
        }

        feed.Step(ToastFeedWidget.EnterSeconds);
        feed.Arrange(font);
        feed.Box(0, 1000f, 0f).Height.Should().BeGreaterThan(ToastFeedWidget.BoxHeight, "each takes two lines");
        return feed;
    }

    private static RectangleF LongestWorldEventBox(BitmapFont font, int width) =>
        s_eventPhases
            .Select(phase => WorldEventBannerWidget.Box(
                font,
                width,
                GameText.Get($"event.blood_moon.{phase}_title"),
                GameText.Get($"event.blood_moon.{phase}_sub")))
            .MaxBy(static box => box.Width);

    private static (RectangleF Box, string Id) LongestAchievementBox(BitmapFont font, int width)
    {
        AchievementBannerWidget widget = new();
        return AchievementCatalog.Embedded.Achievements
            .Select(definition =>
            {
                widget.Show(definition.Id);
                return (Box: widget.Box(font, width), definition.Id);
            })
            .MaxBy(static entry => entry.Box.Width);
    }

    private static BitmapFont Bake()
    {
        LocaleInfo vi = GameText.Current.Locales.Single(static locale => locale.Code == "vi");
        return TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(vi));
    }

    private static HudOverlayRenderer Hud(HudUiState state, bool showMinimap) =>
        new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(),
            new HudStores(string.Empty, SettingsFiles.With(files => files.Settings.Settings.Display.ShowMinimap = showMinimap)),
            Substitute.For<IVectorArtLibrary>(), state);
}
