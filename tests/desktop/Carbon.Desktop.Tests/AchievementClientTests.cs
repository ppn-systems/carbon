// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Adventures.Achievements;
using Carbon.Contracts.Adventures.Achievements.S2C;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.S2C;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Hud.Banners;
using Carbon.App.Hud.Codex;
using Carbon.App.Hud.Elements.Notices;
using Carbon.App.Networking.Activities;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Progression.Achievements;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-108 on the client: pushed titles and progress, the codex tab, the banner and the texts.</summary>
[Collection("GameText")]
public sealed class AchievementClientTests
{
    [Fact]
    public void Session_KeepsTitlesAsTheyChange_AndForgetsThemOnReset()
    {
        AchievementSession session = new(Outbox.Offline, new SyncedAchievementCatalog());

        using (PlayerTitlesChangedEvent all = new() { Replace = true, Titles = [new PlayerTitleWire { Name = "Ann", TitleId = "slayer" }, new PlayerTitleWire { Name = "Bob", TitleId = "angler" }] })
        {
            session.OnTitles(all);
        }

        using (PlayerTitlesChangedEvent change = new() { Titles = [new PlayerTitleWire { Name = "Ann", TitleId = string.Empty }, new PlayerTitleWire { Name = "Bob", TitleId = "smith" }] })
        {
            session.OnTitles(change);
        }

        session.GetTitle("Ann").Should().BeEmpty();
        session.GetTitle("bob").Should().Be("smith");
        session.Reset();
        session.GetTitle("Bob").Should().BeEmpty();
    }

    [Fact]
    public void Session_QueuesABannerOnlyForWhatWasJustEarned()
    {
        AchievementSession session = new(Outbox.Offline, new SyncedAchievementCatalog());
        using (AchievementsChangedEvent status = new() { TitleId = "slayer", Counters = [1_000U], EarnedIds = ["kill_10", "kill_1000"] })
        {
            session.OnStatus(status);
        }

        session.TryTakeEarnedAchievement(out _).Should().BeFalse("a status at login shows no banner");
        session.View.Count(AchievementCounter.MonsterKills).Should().Be(1_000U);
        session.View.Earned.Should().Contain("kill_1000");

        using (SystemNoticeEvent notice = new() { Kind = SystemNoticeKind.AchievementEarned, Args = ["fish_1"] })
        {
            session.OnNotice(notice);
        }

        AchievementBannerWidget banner = new();
        banner.Step(0.1f, session);
        banner.AchievementId.Should().Be("fish_1");
        banner.IsVisible.Should().BeTrue();
        banner.Step(AchievementBannerWidget.ShowSeconds + 0.1f, session);
        banner.IsVisible.Should().BeFalse();
    }

    [Fact]
    public void CodexTab_AsksForProgress_AndChoosesOnlyAnEarnedTitle()
    {
        IWorldSession world = QuietWorld.For<IWorldSession>();
        world.Achievements.View.Returns(new AchievementView(new uint[AchievementCatalog.CounterCount], FrozenSet.ToFrozenSet(["fish_250"]), string.Empty));
        world.Achievements.Catalog.Returns(AchievementCatalog.Embedded);
        IAchievementSession achievements = world.Achievements;
        CodexAchievementsPage page = new(achievements);
        CodexModalState state = new() { ActiveTab = CodexModalTab.Achievements, SelectedAchievementGroup = AchievementGroup.Life };
        CodexModalLayout layout = CodexModalLayout.Compute(1280, 720);
        CodexAchievementsLayout tab = new(layout);

        page.Prepare(Frame(state, layout, 1f));
        page.Prepare(Frame(state, layout, 1.02f));
        achievements.Received(1).RefreshAchievements();

        int angler = RowOf(AchievementGroup.Life, "fish_250");
        int forager = RowOf(AchievementGroup.Life, "harvest_1000");
        page.HandleClick(Centre(tab.UseTitleRect(forager)), in layout, state);
        achievements.DidNotReceive().SelectTitle(Arg.Any<string>());
        page.HandleClick(Centre(tab.UseTitleRect(angler)), in layout, state);
        achievements.Received(1).SelectTitle("angler");
        page.HandleClick(Centre(tab.ClearTitleRect), in layout, state);
        achievements.Received(1).SelectTitle(string.Empty);
        page.HandleClick(Centre(tab.GroupRect((int)AchievementGroup.Challenge)), in layout, state);
        state.SelectedAchievementGroup.Should().Be(AchievementGroup.Challenge);
    }

    // ADR-223 D6: neither end of the story shows before it is earned, and the other one never does.
    [Theory]
    [InlineData(null, 6)]
    [InlineData("story_keeper", 7)]
    [InlineData("story_returner", 7)]
    public void CodexTab_LeavesOutAStoryAchievementThatWasNotEarned(string? earned, int rows)
    {
        IWorldSession world = QuietWorld.For<IWorldSession>();
        world.Achievements.View.Returns(new AchievementView(
            new uint[AchievementCatalog.CounterCount], FrozenSet.ToFrozenSet(earned is null ? [] : new[] { earned }), string.Empty));
        world.Achievements.Catalog.Returns(AchievementCatalog.Embedded);
        CodexAchievementsPage page = new(world.Achievements);
        CodexModalState state = new() { ActiveTab = CodexModalTab.Achievements, SelectedAchievementGroup = AchievementGroup.Life };

        page.Prepare(Frame(state, CodexModalLayout.Compute(1280, 720), 1f));

        state.AchievementScroll.Total.Should().Be(rows);
    }

    [Theory]
    [InlineData("vi")]
    [InlineData("en")]
    public void EveryAchievementTitleAndCounter_HasItsText(string language)
    {
        string previous = GameText.Current.Language;
        try
        {
            GameText.Current.SetLanguage(language).Should().BeTrue();
            foreach (AchievementDefinition definition in AchievementCatalog.Embedded.Achievements)
            {
                string name = "achievement." + definition.Id;
                GameText.Get(name).Should().NotBe(name);
                string counter = "achievement.counter." + AchievementText.CounterKey(definition.Counter);
                GameText.Get(counter).Should().NotBe(counter);
                if (definition.Title.Length > 0)
                {
                    GameText.Get("title." + definition.Title).Should().NotBe("title." + definition.Title);
                }
            }

            Enum.GetValues<AchievementCounter>().Select(AchievementText.CounterKey).Should().OnlyHaveUniqueItems();
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    [Fact]
    public void MainHud_DrawsTheBanner_AndTheCodexHasFourTabs()
    {
        HudLists.Of(c => c.MainHud).Should().Contain(typeof(AchievementBannerElement));
        CodexModalLayout layout = CodexModalLayout.Compute(1280, 720);
        CodexAchievementsLayout tab = new(layout);
        layout.TabRect(CodexModalTab.Achievements).Right.Should().BeLessThanOrEqualTo(layout.Window.Right);
        layout.TabRect(CodexModalTab.Achievements).X.Should().BeGreaterThanOrEqualTo(layout.TabRect(CodexModalTab.Compendium).Right);
        tab.ListBounds.Bottom.Should().BeLessThanOrEqualTo(layout.RightPane.Bottom);
        tab.GroupRect(CodexAchievementsPage.Groups - 1).Bottom.Should().BeLessThan(tab.ClearTitleRect.Y - 26f);
    }

    private static CodexFrame Frame(CodexModalState state, CodexModalLayout layout, float time) =>
        new(new WindowFrame(null, null!, null!, null!, null!, default, Matrix4x4.Identity, 1280, 720, null, time, 1f), state, layout, PointerDown: false);

    private static int RowOf(AchievementGroup group, string id) =>
        AchievementCatalog.Embedded.Achievements.Where(a => a.Group == group).Select(a => a.Id).ToList().IndexOf(id);

    private static Vector2 Centre(Carbon.Graphics.Batching.Common.RectangleF rect) =>
        new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}
