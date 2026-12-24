// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World.Treasure;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Treasure;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A treasure can be dug in every world: ADR-088 names no limit, so singleplayer has its two buttons too.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TreasureCard_DigAndGiveUp_WorkInEveryWorld(bool singleplayer)
    {
        this.Hud.IsSingleplayer = singleplayer;
        _fake.Treasure = new TreasureView(TreasureEvent.Circle, 2, 10, 20, 24);
        this.Frame();
        HudOverlayRenderer hud = _scene.HudRenderer!;
        hud.UiScale.Resize(1280, 720);
        float top = hud.GetTreasureTrackerTop(hud.UiScale.CanvasWidth);

        this.Click(MouseButton.Left, this.Screen(TreasureTrackerWidget.DigRect(hud.UiScale.CanvasWidth, top)));
        this.Click(MouseButton.Left, this.Screen(TreasureTrackerWidget.GiveUpRect(hud.UiScale.CanvasWidth, top)));

        this.Frame(); // the card is told on the next frame that the question is open
        _fake.Digs.Should().Be(1);
        _fake.GivenUp.Should().Be(0);
        this.Hud.TreasureConfirmingGiveUp.Should().BeTrue("the question is asked before the hunt is given up");

        this.Click(MouseButton.Left, this.Screen(TreasureTrackerWidget.GiveUpRect(hud.UiScale.CanvasWidth, top)));

        _fake.GivenUp.Should().Be(1);
    }

    private Vector2 Screen(RectangleF onCanvas) => onCanvas.Center * _scene.HudRenderer!.UiScale.Scale;
}
