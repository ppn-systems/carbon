// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Status.Vitals;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Bars;

/// <summary>The bar of a soak in a hot spring (ADR-213).</summary>
internal sealed class SoakBarElement(IWorldCombatView combat, IWorldEconomyView economy) : ElementView
{
    private readonly SoakBarWidget _widget = new();

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame frame) => _widget.DrawSkin(
        spriteBatch, frame.Skin, combat.Needs, economy.Travel.Journey.Preparing, frame.ViewportWidth, frame.ViewportHeight, frame.AnimTime);

    internal override void DrawGeometry(in ElementFrame f) =>
        _widget.DrawGeometry(f.Geometry, combat.Needs, economy.Travel.Journey.Preparing, f.ViewportWidth, f.ViewportHeight, f.AnimTime);

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f) => _widget.DrawText(
        spriteBatch, f.Fonts.Ui, combat.Needs, economy.Travel.Journey.Preparing, f.ViewportWidth, f.ViewportHeight, f.AnimTime);
}
