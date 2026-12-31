// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Minimap.Travel;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>The cast bar of a journey being prepared (ADR-187).</summary>
internal sealed class JourneyBarElement(IWorldEconomyView economy) : HudElementView
{
    private readonly JourneyBarWidget _widget = new();

    internal override void DrawGeometry(in HudFrame f)
    {
        JourneyView journey = economy.Travel.Journey;
        _widget.DrawGeometry(f.Geometry, in journey, f.ViewportWidth, f.ViewportHeight, f.AnimTime);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawText(spriteBatch, f.Fonts.Ui, economy.Travel, f.ViewportWidth, f.ViewportHeight, f.AnimTime);
}
