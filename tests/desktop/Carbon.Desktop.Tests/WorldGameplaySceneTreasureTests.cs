// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Hud.Activities.Treasure;
using Carbon.Desktop.Hud.Composition;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A treasure can be dug in every world: ADR-088 names no limit, so singleplayer has its two buttons too.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TreasureCard_DigAndTheQuestionBeforeGivingUp_WorkInEveryWorld(bool singleplayer)
    {
        this.Hud.IsOwnWorld = singleplayer;
        _fake.Treasure = new TreasureView(TreasureEvent.Circle, 2, 10, 20, 24);
        this.Frame();
        HudOverlayRenderer hud = _scene.HudRenderer!;
        hud.UiScale.Resize(1280, 720);
        float top = hud.Elements.Column.TreasureTrackerTop(hud.UiScale.CanvasWidth);

        this.Click(MouseButton.Left, this.Screen(TreasureTrackerWidget.DigRect(hud.UiScale.CanvasWidth, top)));
        this.Click(MouseButton.Left, this.Screen(TreasureTrackerWidget.GiveUpRect(hud.UiScale.CanvasWidth, top)));

        this.Frame(); // the card is told on the next frame that the question is open
        _fake.Digs.Should().Be(1);
        _fake.GivenUp.Should().Be(0);
        this.Hud.TreasureConfirmingGiveUp.Should().BeTrue("the question is asked before the hunt is given up");
    }

    private Vector2 Screen(RectangleF onCanvas) => onCanvas.Center * _scene.HudRenderer!.UiScale.Scale;
}
