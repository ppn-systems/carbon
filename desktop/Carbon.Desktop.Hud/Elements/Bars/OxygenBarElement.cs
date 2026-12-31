// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Status.Water;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>The oxygen bar above the vitals while diving (ADR-032).</summary>
internal sealed class OxygenBarElement(IWorldTerrainView terrain) : HudElementView
{
    private readonly OxygenBarWidget _widget = new();

    internal override void DrawGeometry(in HudFrame f)
    {
        WaterView breath = terrain.LocalWater;
        OxygenBarWidget.DrawGeometry(f.Geometry, in breath, f.ViewportWidth, f.ViewportHeight, f.AnimTime);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        WaterView breath = terrain.LocalWater;
        _widget.DrawText(spriteBatch, f.Fonts.Ui, in breath, f.ViewportWidth, f.ViewportHeight);
    }
}
