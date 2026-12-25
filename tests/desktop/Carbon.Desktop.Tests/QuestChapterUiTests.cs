// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Abstractions.Social;
using System;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Windows;
using Carbon.Testing;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Progression.Quests;
using NSubstitute;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Quests;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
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

            new CharacterSheetModalWidget().LevelText(15).Should().Be(expected);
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
        track.Bottom.Should().BeLessThanOrEqualTo(primary.Y);
        reason.X.Should().BeGreaterThanOrEqualTo(primary.Right);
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
        IGameplayController controller = Substitute.For<IGameplayController>();
        using HudOverlayRenderer hud = new(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), new HudUiState(), uiSettings: new UiSettings());
        QuestWindow window = hud.QuestWindow;
        window.Time = clock;
        RectangleF panel = QuestWindowLayout.Panel(1280, 720);
        HudPointer press = new(world, controller, Substitute.For<ITraderSession>(), Substitute.For<ISocialSession>(), QuestWindowLayout.Skip(in panel).Center, 1280, 720);

        _ = window.HandlePointer(in press);
        clock.Advance(TimeSpan.FromSeconds(0.1));
        _ = window.HandlePointer(in press);

        world.Quests.DidNotReceiveWithAnyArgs().TrySend(default, default, default);
        window.IsAskingToSkip(world).Should().BeTrue();

        clock.Advance(TimeSpan.FromSeconds(1.0));
        _ = window.HandlePointer(in press);

        world.Quests.Received(1).TrySend(QuestAction.Skip, 0UL, false);
    }

    private static void Use(string language)
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
        _ = localizer.SetLanguage(language);
        GameText.Current = localizer;
    }

    private static string Body(string quest) => QuestLetter.BodyText(quest);

    private static string Name(string item) => GameText.Get("item." + item + ".name");
}
