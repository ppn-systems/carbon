// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Status.Water;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Bars;

/// <summary>The oxygen bar above the vitals while diving (ADR-032).</summary>
internal sealed class OxygenBarElement(IWorldTerrainView terrain) : ElementView
{
    private readonly OxygenBarWidget _widget = new();

    internal override void DrawGeometry(in ElementFrame f)
    {
        WaterView breath = terrain.LocalWater;
        OxygenBarWidget.DrawGeometry(f.Geometry, in breath, f.ViewportWidth, f.ViewportHeight, f.AnimTime);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f)
    {
        WaterView breath = terrain.LocalWater;
        _widget.DrawText(spriteBatch, f.Fonts.Ui, in breath, f.ViewportWidth, f.ViewportHeight);
    }
}
