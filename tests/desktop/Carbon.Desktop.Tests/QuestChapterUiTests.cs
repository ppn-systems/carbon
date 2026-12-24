// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Tests.Fakes;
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
        RectangleF primary = QuestWindowLayout.Primary(in panel, canSkip);
        RectangleF track = QuestWindowLayout.Track(in panel, canSkip);
        RectangleF last = canSkip ? QuestWindowLayout.Skip(in panel) : track;

        primary.X.Should().BeGreaterThanOrEqualTo(panel.X);
        track.X.Should().BeGreaterThan(primary.X + primary.Width);
        if (canSkip)
        {
            last.X.Should().BeGreaterThan(track.X + track.Width);
        }

        (last.X + last.Width).Should().BeLessThanOrEqualTo(panel.X + panel.Width);
        (last.Y + last.Height).Should().BeLessThanOrEqualTo(panel.Y + panel.Height);
    }

    [Fact]
    public async Task Skip_AsksBeforeTheRewardIsGivenUp()
    {
        SubstituteWorldSession session = new();
        session.Inner.Items.Returns(new SyncedItemCatalog());
        session.Inner.Quests.Returns(QuestCatalog.Embedded);
        session.Inner.Quest.Returns(new QuestView(true, QuestCatalog.Embedded.IndexOf("together_rift_one"), true, 0, true));
        ManualClock clock = new();
        IGameplayController controller = Substitute.For<IGameplayController>();
        using HudOverlayRenderer hud = new(Substitute.For<IGraphicsDevice>(), Substitute.For<IVectorArtLibrary>(), new HudUiState(), uiSettings: new UiSettings());
        QuestWindow window = hud.QuestWindow;
        window.Time = clock;
        RectangleF panel = QuestWindowLayout.Panel(1280, 720);
        HudPointer press = new(session, controller, Substitute.For<ITraderSession>(), QuestWindowLayout.Skip(in panel).Center, 1280, 720);

        _ = window.HandlePointer(in press);
        clock.Advance(0.1);
        _ = window.HandlePointer(in press);

        controller.DidNotReceiveWithAnyArgs().TrySendQuestCommand(default, default, default);
        window.IsAskingToSkip(session).Should().BeTrue();

        clock.Advance(1.0);
        _ = window.HandlePointer(in press);

        controller.Received(1).TrySendQuestCommand(QuestAction.Skip, 0UL, false);
        await ((IAsyncDisposable)session).DisposeAsync().ConfigureAwait(true);
    }

    private static void Use(string language)
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
        _ = localizer.SetLanguage(language);
        GameText.Current = localizer;
    }

    private static string Body(string quest) => QuestModalWidget.BodyText(quest);

    private static string Name(string item) => GameText.Get("item." + item + ".name");
}
