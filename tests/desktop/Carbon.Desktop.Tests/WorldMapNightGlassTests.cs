// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The world map window on the night-glass parts (docs/art/hud-ui.md).</summary>
public sealed class WorldMapNightGlassTests
{
    private const int Width = 1280;
    private const int Height = 720;

    [Fact]
    public void CloseButton_AtTheSharedFramePlace_IsHitWhereItIsDrawn()
    {
        WorldMapLayout layout = WorldMapLayout.Compute(Width, Height);
        RectangleF close = UiWindowFrame.CloseRect(in layout.Window);

        layout.CloseButton.Should().Be(close);
        WorldMapModalWidget.TryHitTestCloseButton(new Vector2(close.X + 1f, close.Y + 1f), Width, Height).Should().BeTrue();
    }
}
