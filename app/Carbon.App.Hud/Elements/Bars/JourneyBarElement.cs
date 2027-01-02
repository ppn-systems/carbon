// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Minimap.Travel;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Bars;

/// <summary>The cast bar of a journey being prepared (ADR-187).</summary>
internal sealed class JourneyBarElement(IWorldEconomyView economy) : ElementView
{
    private readonly JourneyBarWidget _widget = new();

    internal override void DrawGeometry(in ElementFrame f)
    {
        JourneyView journey = economy.Travel.Journey;
        _widget.DrawGeometry(f.Geometry, in journey, f.ViewportWidth, f.ViewportHeight, f.AnimTime);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f) =>
        _widget.DrawText(spriteBatch, f.Fonts.Ui, economy.Travel, f.ViewportWidth, f.ViewportHeight, f.AnimTime);
}
