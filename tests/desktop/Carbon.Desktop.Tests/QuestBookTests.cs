// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Activities.Quests;
using Carbon.App.Hud.Activities.Quests.Story;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Windows.Stations;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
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
        (QuestWindow window, HudOverlay hud, _) = Open(s_quests.Count);
        using HudOverlay held = hud;
        WindowInput pointer = Pointer(QuestWindowLayout.List(QuestWindowLayout.Panel(Width, Height)).Center);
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
        (QuestWindow window, HudOverlay hud, IWorldSession world) = Open(completed);
        using HudOverlay held = hud;
        WindowInput pointer = Pointer(default);
        _ = window.HandleWheel(in pointer, 0);

        window.Log.Entries.Where(e => !e.IsCaption).Select(e => e.Quest).Should().Equal(Enumerable.Range(0, completed + 1));
        window.Log.Entries.Where(e => e.IsCaption).Should().OnlyContain(e => int.Parse(e.TextKey.Split('.')[2], System.Globalization.CultureInfo.InvariantCulture) <= s_quests[completed].Chapter);
    }

    [Fact]
    public void FinishedQuest_IsReadWithoutButtons()
    {
        (QuestWindow window, HudOverlay hud, IWorldSession world) = Open(2, accepted: true, progress: 999);
        using HudOverlay held = hud;
        RectangleF panel = QuestWindowLayout.Panel(Width, Height);
        WindowInput pointer = Pointer(default);
        _ = window.HandleWheel(in pointer, -100);
        window.Log.Rows(QuestWindowLayout.List(in panel)).TryGetRect(1, out RectangleF firstQuest).Should().BeTrue();

        WindowInput pick = pointer with { Mouse = firstQuest.Center };
        _ = window.HandlePointer(in pick);
        window.Log.Chosen.Should().Be(0);
        foreach (RectangleF button in new[] { QuestWindowLayout.Primary(in panel), QuestWindowLayout.Track(in panel), QuestWindowLayout.Skip(in panel) })
        {
            WindowInput press = pointer with { Mouse = button.Center };
            _ = window.HandlePointer(in press);
        }

        world.Quests.DidNotReceiveWithAnyArgs().TryAccept();
        world.Quests.DidNotReceiveWithAnyArgs().TryTurnIn(default, default);
        world.Quests.DidNotReceiveWithAnyArgs().TryTrack(default);
        world.Quests.DidNotReceiveWithAnyArgs().TrySkip();
        FocusTargetsContain(window, QuestWindowLayout.Primary(in panel)).Should().BeFalse();
    }

    [Fact]
    public void TurnIn_IsBlockedWithAReasonUntilTheGoalIsMet()
    {
        int index = Enumerable.Range(0, s_quests.Count).First(i => s_quests[i].Kind != QuestGoalKind.Talk && s_quests[i].Count > 1);
        IWorldSession world = World(index, accepted: true, progress: s_quests[index].Count - 1);

        QuestOffer.CanTurnIn(world, world.Quests, 0UL).Should().BeFalse();
        QuestOffer.BlockedKey(world, world.Quests, 0UL).Should().Be("quest.need_goal");

        world.Quests.View.Returns(new QuestView(true, index, true, s_quests[index].Count, true));
        QuestOffer.CanTurnIn(world, world.Quests, 0UL).Should().BeTrue();
        QuestOffer.BlockedKey(world, world.Quests, 0UL).Should().BeNull();
    }

    [Fact]
    public void TalkQuest_IsTurnedInOnlyBesideItsCharacter()
    {
        IWorldSession world = BesideTalkers();

        QuestOffer.BlockedKey(world, world.Quests, 0UL).Should().Be("quest.talk_hint");
        QuestOffer.BlockedKey(world, world.Quests, ItsCharacter).Should().BeNull();
    }

    [Theory]
    [InlineData(ItsCharacter, true)]
    [InlineData(AnotherCharacter, false)]
    public void TalkQuest_BesideACharacter_TheButtonAgreesWithTheServer(ulong npc, bool turnsIn)
    {
        IWorldSession world = BesideTalkers();
        HudState state = new();
        using HudOverlay hud = new(world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), state);
        hud.QuestWindow.Open(npc);
        WindowInput pointer = Pointer(QuestWindowLayout.Primary(QuestWindowLayout.Panel(Width, Height)).Center);

        _ = hud.QuestWindow.HandlePointer(in pointer);

        QuestOffer.CanTurnIn(world, world.Quests, npc).Should().Be(turnsIn);
        QuestOffer.BlockedKey(world, world.Quests, npc).Should().Be(turnsIn ? null : "quest.talk_hint");
        world.Quests.Received(turnsIn ? 1 : 0).TryTurnIn(npc, 0);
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
        world.Quests.IsGoalNpc(215).Returns(true);
        return world;
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryLetter_FitsBesideThePortrait(string language)
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
        _ = localizer.SetLanguage(language);
        ILocalizer before = GameText.Current;
        GameText.Current = localizer;
        try
        {
            // Every letter as wide as a wide average letter of the game's UI face (Inter), so real text is narrower.
            using Texture2D texture = new(_device.Gl, _device.StateCache, 16, 16);
            BitmapFontAtlas atlas = new(texture);
            foreach (char letter in Enumerable.Range(0, s_quests.Count).SelectMany(i => QuestLetter.Words("quest." + s_quests[i].Id + ".text")).Distinct())
            {
                atlas.AddGlyph(new FontGlyph(letter, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8.6f));
            }

            using BitmapFont font = new("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
            RectangleF body = QuestWindowLayout.Body(QuestWindowLayout.Panel(Width, Height), speaker: true);
            for (int i = 0; i < s_quests.Count; i++)
            {
                float height = font.MeasureString(
                    QuestLetter.Words("quest." + s_quests[i].Id + ".text"), QuestProse.TextWidth(in body), wordWrap: true, UiMetrics.BodyScale).Height;
                height.Should().BeLessThanOrEqualTo(body.Height, "{0} in {1} is read without scrolling", s_quests[i].Id, language);
            }
        }
        finally
        {
            GameText.Current = before;
        }
    }

    private static bool FocusTargetsContain(QuestWindow window, RectangleF rect)
    {
        FocusTargets targets = new();
        window.CollectFocus(targets, Width, Height);
        return Enumerable.Range(0, targets.Count).Any(i => targets[i] == rect);
    }

    private static IWorldSession World(int completed, bool accepted = false, long progress = 0L)
    {
        IWorldSession world = QuietWorld.For<IWorldSession>();
        world.Quests.Catalog.Returns(s_quests);
        world.Quests.View.Returns(new QuestView(true, completed, accepted, progress, false));
        return world;
    }

    private static (QuestWindow Window, HudOverlay Hud, IWorldSession World) Open(int completed, bool accepted = false, long progress = 0L)
    {
        IWorldSession world = World(completed, accepted, progress);
        HudOverlay hud = new(world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), new HudState());
        return (hud.QuestWindow, hud, world);
    }

    private static WindowInput Pointer(System.Numerics.Vector2 mouse) => new(mouse, Width, Height);
}
