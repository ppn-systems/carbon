// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Hud.Activities.Quests;
using Carbon.App.Hud.Character;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Windows.Stations;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Progression.Quests;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client shows for the quest chain: the first night's words, the level and the skip button (ADR-121).</summary>
[Collection("GameText")]
public sealed class QuestChapterUiTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void FirstNightQuests_NameWhatTheThingsAreMadeFrom(string language)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            Use(language);

            Body("first_blade").Should().ContainEquivalentOf(Name("plant_fiber"), "the sword takes planks and fiber");
            Body("first_fire").Should().ContainEquivalentOf(Name("plant_fiber")).And.ContainEquivalentOf(Name("wood_hammer"), "only a hammer raises the campfire");
            Body("first_fire").Should().Contain(language == "en" ? "rope" : "dây thừng");
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    [Theory]
    [InlineData("en", "Level 15")]
    [InlineData("vi", "Cấp 15")]
    public void CharacterSheet_NamesTheLevelTheQuestsAskFor(string language, string expected)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            Use(language);

            Sheet().LevelText(15).Should().Be(expected);
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void QuestBookButtons_DoNotOverlapAndStayInsideTheBook(bool canSkip)
    {
        RectangleF panel = QuestWindowLayout.Panel(1280, 720);
        RectangleF card = QuestWindowLayout.Card(in panel);
        RectangleF primary = QuestWindowLayout.Primary(in panel);
        RectangleF track = QuestWindowLayout.Track(in panel);
        RectangleF skip = QuestWindowLayout.Skip(in panel);
        RectangleF reason = QuestWindowLayout.Reason(in panel, canSkip);

        primary.X.Should().BeGreaterThanOrEqualTo(card.X);
        primary.Bottom.Should().BeLessThanOrEqualTo(track.Y);
        primary.Right.Should().BeLessThanOrEqualTo(card.Right);
        track.X.Should().BeGreaterThanOrEqualTo(card.X);
        reason.X.Should().BeGreaterThanOrEqualTo(track.Right);
        if (canSkip)
        {
            reason.Right.Should().BeLessThanOrEqualTo(skip.X);
        }

        skip.Right.Should().BeLessThanOrEqualTo(card.Right);
        skip.Bottom.Should().BeLessThanOrEqualTo(card.Bottom);
        card.Bottom.Should().BeLessThanOrEqualTo(panel.Bottom);
    }

    [Fact]
    public void Skip_AsksBeforeTheRewardIsGivenUp()
    {
        IWorldSession world = QuietWorld.For<IWorldSession>();
        world.Quests.Catalog.Returns(QuestCatalog.Embedded);
        world.Quests.View.Returns(new QuestView(true, QuestCatalog.Embedded.IndexOf("together_rift_one"), true, 0, true));
        ManualClock clock = new();
        using HudOverlay hud = new(world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), new HudState());
        QuestWindow window = hud.QuestWindow;
        window.Time = clock;
        RectangleF panel = QuestWindowLayout.Panel(1280, 720);
        WindowInput press = new(QuestWindowLayout.Skip(in panel).Center, 1280, 720);

        _ = window.HandlePointer(in press);
        clock.Advance(TimeSpan.FromSeconds(0.1));
        _ = window.HandlePointer(in press);

        world.Quests.DidNotReceiveWithAnyArgs().TryAccept();
        world.Quests.DidNotReceiveWithAnyArgs().TryTurnIn(default, default);
        world.Quests.DidNotReceiveWithAnyArgs().TryTrack(default);
        world.Quests.DidNotReceiveWithAnyArgs().TrySkip();
        window.IsAskingToSkip(world.Quests).Should().BeTrue();

        clock.Advance(TimeSpan.FromSeconds(1.0));
        _ = window.HandlePointer(in press);

        world.Quests.Received(1).TrySkip();
    }

    private static void Use(string language)
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
        _ = localizer.SetLanguage(language);
        GameText.Current = localizer;
    }

    // What a letter tells about making a thing: its words and the hint set apart from them.
    private static string Body(string quest) => QuestLetter.Words("quest." + quest + ".text") + " " + QuestLetter.Words("quest." + quest + ".hint");

    private static string Name(string item) => GameText.Get("item." + item + ".name");

    private static CharacterSheetModalWidget Sheet()
    {
        IWorldSession quiet = QuietWorld.Session();
        return new CharacterSheetModalWidget(quiet, quiet, quiet, quiet.Achievements);
    }
}
