// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Quests;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The list of the quest book and what the letter of a quest offers.</summary>
[Collection("GameText")]
public sealed class QuestBookTests : System.IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const ulong ItsCharacter = 7UL;
    private const ulong AnotherCharacter = 8UL;

    private static readonly QuestCatalog s_quests = QuestCatalog.Embedded;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());

    public void Dispose() => _device.Dispose();

    [Fact]
    public void List_ScrollsThroughEveryFinishedQuestAndStopsAtBothEnds()
    {
        (QuestWindow window, HudOverlayRenderer hud, IWorldSession world) = Open(s_quests.Count);
        using HudOverlayRenderer held = hud;
        HudPointer pointer = Pointer(world, QuestWindowLayout.List(QuestWindowLayout.Panel(Width, Height)).Center);
        _ = window.HandleWheel(in pointer, 0);
        int first = window.Log.Range.First;

        window.Log.Range.IsScrollable.Should().BeTrue("55 quests and their chapters do not fit");
        first.Should().Be(window.Log.Range.Max, "the book opens at the newest quest");
        _ = window.HandleWheel(in pointer, -1);
        window.Log.Range.First.Should().Be(first - 1, "one step away from the player shows earlier rows");
        _ = window.HandleWheel(in pointer, 1);
        window.Log.Range.First.Should().Be(first, "one step towards the player shows later rows");
        _ = window.HandleWheel(in pointer, 5);
        window.Log.Range.First.Should().Be(first);
        _ = window.HandleWheel(in pointer, -500);
        window.Log.Range.First.Should().Be(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(30)]
    public void List_NeverNamesALaterQuest(int completed)
    {
        (QuestWindow window, HudOverlayRenderer hud, IWorldSession world) = Open(completed);
        using HudOverlayRenderer held = hud;
        HudPointer pointer = Pointer(world, default);
        _ = window.HandleWheel(in pointer, 0);

        window.Log.Entries.Where(e => !e.IsCaption).Select(e => e.Quest).Should().Equal(Enumerable.Range(0, completed + 1));
        window.Log.Entries.Where(e => e.IsCaption).Should().OnlyContain(e => int.Parse(e.TextKey.Split('.')[2], System.Globalization.CultureInfo.InvariantCulture) <= s_quests[completed].Chapter);
    }

    [Fact]
    public void FinishedQuest_IsReadWithoutButtons()
    {
        (QuestWindow window, HudOverlayRenderer hud, IWorldSession world) = Open(2, accepted: true, progress: 999);
        using HudOverlayRenderer held = hud;
        IGameplayController controller = Substitute.For<IGameplayController>();
        RectangleF panel = QuestWindowLayout.Panel(Width, Height);
        HudPointer pointer = Pointer(world, default, controller);
        _ = window.HandleWheel(in pointer, -100);
        window.Log.Rows(QuestWindowLayout.List(in panel)).TryGetRect(1, out RectangleF firstQuest).Should().BeTrue();

        HudPointer pick = pointer with { Mouse = firstQuest.Center };
        _ = window.HandlePointer(in pick);
        window.Log.Chosen.Should().Be(0);
        foreach (RectangleF button in new[] { QuestWindowLayout.Primary(in panel), QuestWindowLayout.Track(in panel), QuestWindowLayout.Skip(in panel) })
        {
            HudPointer press = pointer with { Mouse = button.Center };
            _ = window.HandlePointer(in press);
        }

        controller.DidNotReceiveWithAnyArgs().TrySendQuestCommand(default, default, default);
        HudFocusTargetsContain(window, world, QuestWindowLayout.Primary(in panel)).Should().BeFalse();
    }

    [Fact]
    public void TurnIn_IsBlockedWithAReasonUntilTheGoalIsMet()
    {
        int index = Enumerable.Range(0, s_quests.Count).First(i => s_quests[i].Kind != QuestGoalKind.Talk && s_quests[i].Count > 1);
        IWorldSession world = World(index, accepted: true, progress: s_quests[index].Count - 1);

        QuestOffer.CanTurnIn(world, 0UL).Should().BeFalse();
        QuestOffer.BlockedKey(world, 0UL).Should().Be("quest.need_goal");

        world.Quest.Returns(new QuestView(true, index, true, s_quests[index].Count, true));
        QuestOffer.CanTurnIn(world, 0UL).Should().BeTrue();
        QuestOffer.BlockedKey(world, 0UL).Should().BeNull();
    }

    [Fact]
    public void TalkQuest_IsTurnedInOnlyBesideItsCharacter()
    {
        IWorldSession world = BesideTalkers();

        QuestOffer.BlockedKey(world, 0UL).Should().Be("quest.talk_hint");
        QuestOffer.BlockedKey(world, ItsCharacter).Should().BeNull();
    }

    [Theory]
    [InlineData(ItsCharacter, true)]
    [InlineData(AnotherCharacter, false)]
    public void TalkQuest_BesideACharacter_TheButtonAgreesWithTheServer(ulong npc, bool turnsIn)
    {
        IWorldSession world = BesideTalkers();
        HudUiState state = new() { QuestNpcNetworkId = npc };
        using HudOverlayRenderer hud = new(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), state, uiSettings: new UiSettings());
        IGameplayController controller = Substitute.For<IGameplayController>();
        HudPointer pointer = Pointer(world, QuestWindowLayout.Primary(QuestWindowLayout.Panel(Width, Height)).Center, controller);

        _ = hud.QuestWindow.HandlePointer(in pointer);

        QuestOffer.CanTurnIn(world, npc).Should().Be(turnsIn);
        QuestOffer.BlockedKey(world, npc).Should().Be(turnsIn ? null : "quest.talk_hint");
        controller.Received(turnsIn ? 1 : 0).TrySendQuestCommand(QuestAction.TurnIn, npc, false);
    }

    // The first talk quest, accepted, with the character it names and another one in sight.
    private static IWorldSession BesideTalkers()
    {
        int index = Enumerable.Range(0, s_quests.Count).First(i => s_quests[i].Kind == QuestGoalKind.Talk);
        IWorldSession world = World(index, accepted: true);
        world.RemoteEntities.Returns(
        [
            new RemoteEntityView(ItsCharacter, EntityKind.Npc, string.Empty, default, default, 8f, 1f, 1f, ArchetypeId: 215),
            new RemoteEntityView(AnotherCharacter, EntityKind.Npc, string.Empty, default, default, 8f, 1f, 1f, ArchetypeId: 204),
        ]);
        world.IsQuestGoalNpc(215).Returns(true);
        return world;
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryLetter_FitsBesideThePortrait(string language)
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
        _ = localizer.SetLanguage(language);
        ILocalizer before = GameText.Current;
        GameText.Current = localizer;
        try
        {
            // Every letter as wide as a wide average letter of the game's UI face (Inter), so real text is narrower.
            using Texture2D texture = new(_device.Gl, _device.StateCache, 16, 16);
            BitmapFontAtlas atlas = new(texture);
            foreach (char letter in Enumerable.Range(0, s_quests.Count).SelectMany(i => QuestLetter.BodyText(s_quests[i].Id)).Distinct())
            {
                atlas.AddGlyph(new FontGlyph(letter, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8.6f));
            }

            using BitmapFont font = new("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
            RectangleF words = QuestWindowLayout.Words(QuestWindowLayout.Panel(Width, Height), speaker: true);
            float title = System.MathF.Round(font.LineHeight * UiMetrics.TitleScale) + UiMetrics.Space2;
            for (int i = 0; i < s_quests.Count; i++)
            {
                float height = font.MeasureString(QuestLetter.BodyText(s_quests[i].Id), words.Width, wordWrap: true, UiMetrics.BodyScale).Height;
                (title + height).Should().BeLessThanOrEqualTo(words.Height, "{0} in {1}", s_quests[i].Id, language);
            }
        }
        finally
        {
            GameText.Current = before;
        }
    }

    private static bool HudFocusTargetsContain(QuestWindow window, IWorldSession world, RectangleF rect)
    {
        HudFocusTargets targets = new();
        window.CollectFocus(targets, world, Width, Height);
        return Enumerable.Range(0, targets.Count).Any(i => targets[i] == rect);
    }

    private static IWorldSession World(int completed, bool accepted = false, long progress = 0L)
    {
        IWorldSession world = Substitute.For<IWorldSession>();
        world.Quests.Returns(s_quests);
        world.Quest.Returns(new QuestView(true, completed, accepted, progress, false));
        return world;
    }

    private static (QuestWindow Window, HudOverlayRenderer Hud, IWorldSession World) Open(int completed, bool accepted = false, long progress = 0L)
    {
        HudOverlayRenderer hud = new(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), new HudUiState(), uiSettings: new UiSettings());
        return (hud.QuestWindow, hud, World(completed, accepted, progress));
    }

    private static HudPointer Pointer(IWorldSession world, System.Numerics.Vector2 mouse, IGameplayController? controller = null) =>
        new(world, controller ?? Substitute.For<IGameplayController>(), Substitute.For<ITraderSession>(), Substitute.For<ISocialSession>(), mouse, Width, Height);
}
