// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Activities.Quests;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows.Stations;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Progression.Quests;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A finished letter is seen finished before the next one takes its place.</summary>
public sealed class QuestHandInTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private static readonly QuestCatalog s_quests = QuestCatalog.Embedded;
    private static readonly int s_gather = Enumerable.Range(1, s_quests.Count - 1).First(i => s_quests[i].Kind == QuestGoalKind.Gather);

    private readonly WindowRecordStage _stage = new();

    public QuestHandInTests()
    {
        _ = _stage.World.Inner.Quests.Catalog.Returns(s_quests);
        _ = _stage.World.Inner.ChunkWorld.Returns(new ChunkWorld2D(new ProceduralWorldGenerator(9001UL), 32f));
        _ = _stage.World.Inner.Monsters.Returns(new SyncedMonsterCatalog());
        _ = _stage.World.Inner.Quests.TryAccept().Returns(true);
        _ = _stage.World.Inner.Quests.TryTurnIn(default).ReturnsForAnyArgs(true);
        this.Stand(s_gather, progress: s_quests[s_gather].Count);
        this.Window.Open(0UL);
    }

    public void Dispose() => _stage.Dispose();

    private QuestWindow Window => _stage.Hud.QuestWindow;

    [Fact]
    public void HandIn_KeepsTheFinishedLetterUntilTheMomentIsOver()
    {
        this.PressHandIn();
        this.Stand(s_gather + 1, progress: 0L);
        _stage.Draw(this.Window, Width, Height, at: 2f);

        this.Window.Log.Chosen.Should().Be(s_gather, "the letter handed in stays");
        _stage.Draw(this.Window, Width, Height, at: 2f + HandInMoment.Seconds - 0.01f);
        this.Window.Log.Chosen.Should().Be(s_gather);
        _stage.Draw(this.Window, Width, Height, at: 2.01f + HandInMoment.Seconds);

        this.Window.Log.Chosen.Should().Be(s_gather + 1);
    }

    [Fact]
    public void APressDuringTheMoment_EndsIt_AndSendsNothing()
    {
        this.PressHandIn();
        this.Stand(s_gather + 1, progress: 0L);
        _stage.Draw(this.Window, Width, Height, at: 2f);
        _stage.World.Inner.Quests.ClearReceivedCalls();

        this.Press(QuestWindowLayout.Primary(QuestWindowLayout.Panel(Width, Height)));
        _stage.Draw(this.Window, Width, Height, at: 2.1f);

        this.Window.Log.Chosen.Should().Be(s_gather + 1);
        _ = _stage.World.Inner.Quests.DidNotReceiveWithAnyArgs().TryAccept();
        _ = _stage.World.Inner.Quests.DidNotReceiveWithAnyArgs().TryTurnIn(default);
        _ = _stage.World.Inner.Quests.DidNotReceiveWithAnyArgs().TryTrack(default);
        _ = _stage.World.Inner.Quests.DidNotReceiveWithAnyArgs().TrySkip();
    }

    [Fact]
    public void BeforeTheServerAnswers_ThereIsNoMoment()
    {
        this.PressHandIn();
        _stage.Draw(this.Window, Width, Height, at: 2f);

        this.Window.HandIn.Shown.Should().BeNull();
    }

    private void PressHandIn()
    {
        _stage.Draw(this.Window, Width, Height, at: 1f);
        this.Press(QuestWindowLayout.Primary(QuestWindowLayout.Panel(Width, Height)));
        _ = _stage.World.Inner.Quests.Received(1).TryTurnIn(0UL);
    }

    private void Press(RectangleF rect)
    {
        HudWindowInput press = new(rect.Center, Width, Height, LeftPressed: true);
        _ = this.Window.HandlePointer(_stage.World, in press);
    }

    private void Stand(int completed, long progress) =>
        _stage.World.Inner.Quests.View.Returns(new QuestView(true, completed, true, progress, false));
}
