// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Gameplay.Automation;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Desktop.Tests.Fakes;
using Carbon.ScreenshotTool;
using Carbon.ScreenshotTool.Drivers;
using Carbon.ScreenshotTool.Previews;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A screenshot scenario names only scenes the tool can reach, and fails when its scene is not on screen.</summary>
public sealed class CaptureSceneTests
{
    public static TheoryData<string, string> MenuScenes => Knobs("CARBON_CAPTURE_SCENE");

    public static TheoryData<string, string> Previews => Knobs("CARBON_UI_PREVIEW");

    private static TheoryData<string, string> Knobs(string knob)
    {
        TheoryData<string, string> data = [];
        foreach ((string name, _, string client) in Scenarios())
        {
            foreach (string word in client.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (word.StartsWith(knob + "=", StringComparison.Ordinal))
                {
                    data.Add(name, word[(knob.Length + 1)..]);
                }
            }
        }

        return data;
    }

    public static TheoryData<string, string> Modals => Knobs("CARBON_CAPTURE_MODAL");

    [Theory]
    [MemberData(nameof(Modals))]
    public void Scenario_Window_IsOneTheCheckOrADriverAnswersFor(string scenario, string modal)
    {
        CaptureSetup setup = new(QuietWorld.For<IWorldSession>(), Hud: null!, new AutomationOptions { CaptureModal = modal }, new PathOptions(),
            ToolWords.Read(static _ => null));
        CaptureDrivers drivers = new(DriverList.Create(setup, PreviewList.Create(Seed(""))));

        (drivers.ReportsItsWindow || SceneCheck.KnowsModal(modal)).Should().BeTrue($"{scenario} names it");
    }

    [Theory]
    [MemberData(nameof(MenuScenes))]
    public void Scenario_MenuScene_IsOneTheToolCanOpen(string scenario, string scene) =>
        MenuCaptureScenes.Knows(scene).Should().BeTrue($"{scenario} names it");

    [Theory]
    [MemberData(nameof(Previews))]
    public void Scenario_UiPreview_IsOneTheClientDraws(string scenario, string preview) =>
        PreviewList.Knows(preview).Should().BeTrue($"{scenario} names it");

    [Fact]
    public void Scenarios_Names_AreUniqueAndShortEnoughForAnAccount()
    {
        List<string> names = [.. Scenarios().Select(s => s.Name)];

        names.Should().OnlyHaveUniqueItems().And.OnlyContain(n => n.Length <= 18);
    }

    [Fact]
    public void Scenarios_Words_AreNotTheSameForTwoNames()
    {
        IEnumerable<string> twins = Scenarios()
            .GroupBy(s => (Words(s.Server), Words(s.Client)))
            .Where(group => group.Count() > 1)
            .Select(group => string.Join(" and ", group.Select(s => s.Name)));

        twins.Should().BeEmpty("two names for one picture tell a reader nothing");
    }

    [Theory]
    [InlineData("characters")]
    [InlineData("roster")]
    public void Knows_RetiredScreen_IsFalse(string scene) => MenuCaptureScenes.Knows(scene).Should().BeFalse();

    [Theory]
    [InlineData("login")]
    [InlineData("register")]
    public void Shows_JoinScreenBeforeTheGate_IsFalse(string scene) => MenuCaptureScenes.Shows(scene, current: null).Should().BeFalse();

    [Theory]
    [InlineData("loot-row")]
    [InlineData("vitals-low")]
    [InlineData("skills-cooldown")]
    [InlineData("skill-cast")]
    public void Failure_SampleThatNeverReachedTheSession_NamesIt(string preview) =>
        PreviewList.Create(Seed(preview)).Failure.Should().Contain(preview);

    [Theory]
    [InlineData("1")]
    [InlineData("fireball")]
    public void Failure_AskedSkillNotCast_NamesIt(string requested) =>
        new SkillCastCaptureDriver(QuietWorld.For<IWorldSession>(), requested).Failure.Should().Contain(requested);

    [Fact]
    public void Failure_NoCastAsked_IsNull() => new SkillCastCaptureDriver(QuietWorld.For<IWorldSession>(), requested: null).Failure.Should().BeNull();

    [Fact]
    public void Missing_PlainWorldScenario_IsReached() => Missing(new AutomationOptions()).Should().BeNull();

    [Fact]
    public void Missing_MenuScenarioThatEnteredTheWorld_NamesTheScreen() =>
        Missing(new AutomationOptions(), new ToolWords { CaptureScene = "profile" }).Should().Contain("profile");

    [Fact]
    public void Missing_UnknownPreview_NamesIt() =>
        Missing(new AutomationOptions { UiPreview = "signed-in" }).Should().Contain("signed-in");

    [Theory]
    [InlineData("skills")]
    [InlineData("map")]
    [InlineData("nothing")]
    public void Missing_WindowThatIsNotOpen_NamesIt(string modal) =>
        Missing(new AutomationOptions { CaptureModal = modal }).Should().Contain(modal);

    [Fact]
    public void Missing_TraderThatNeverAnswered_NamesTheWindow() =>
        Missing(new AutomationOptions { OpenTrader = true }).Should().Contain("trader");

    [Theory]
    [InlineData("target", false)]
    [InlineData("invite", false)]
    [InlineData("request", true)]
    public void TradeSceneShown_NoPlayerTargeted(string mode, bool shown) =>
        PlayerTradeCaptureAutomation.IsSceneShown(mode, new HudUiState(), Substitute.For<IPlayerTradeSession>()).Should().Be(shown);

    [Fact]
    public void TradeSceneShown_OnePlayerTargeted_IsTheTargetScene_NotTheInvite()
    {
        HudUiState state = new();
        state.FocusPlayerTarget(7UL);

        PlayerTradeCaptureAutomation.IsSceneShown("target", state, Substitute.For<IPlayerTradeSession>()).Should().BeTrue();
        PlayerTradeCaptureAutomation.IsSceneShown("invite", state, Substitute.For<IPlayerTradeSession>()).Should().BeFalse();
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("claim")]
    public void MailSceneShown_WindowWithNoOpenLetter_IsNot(string mode) =>
        MailAutomation.IsSceneShown(mode, new MailContents(0, 0, [], 0, 0, 0, 0), new MailViewState()).Should().BeFalse();

    [Fact]
    public void SampleLanguages_OfTheLanguageList_AreWhole_AndFillIt()
    {
        CaptureListSamples.SampleLanguages("vi").Should().Match<Localizer>(static localizer =>
            localizer.Language == "vi" && localizer.Locales.Count(static locale => locale.Code.StartsWith('x')) == 9);
    }

    // A sample preview's failure needs no HUD.
    private static PreviewSeed Seed(string name) =>
        new(QuietWorld.For<IWorldSession>(), Hud: null!, ToolWords.Read(static _ => null), name, Argument: string.Empty);

    private static string? Missing(AutomationOptions options, ToolWords? words = null) =>
        SceneCheck.Missing(words ?? new ToolWords(), options, new HudUiState(), QuietWorld.For<IWorldSession>(), chatOffer: false, windowReported: false);

    private static string Words(string env) =>
        string.Join(' ', env.Split(' ', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal));

    private static IEnumerable<(string Name, string Server, string Client)> Scenarios()
    {
        string dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "tools", "screenshots", "scenarios.txt")))
        {
            dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar))
                ?? throw new InvalidOperationException("Repository root not found.");
        }

        foreach (string raw in File.ReadLines(Path.Combine(dir, "tools", "screenshots", "scenarios.txt")))
        {
            string line = raw.Split('#')[0].Trim();
            if (line.Length > 0)
            {
                string[] parts = line.Split('|');
                yield return (parts[0].Trim(), parts.Length > 1 ? parts[1].Trim() : string.Empty, parts.Length > 2 ? parts[2].Trim() : string.Empty);
            }
        }
    }
}
