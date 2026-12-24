// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Bounties;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Compact tracker below the right-hand column showing active daily bounties (ADR-077).</summary>
internal sealed class BountyTrackerElement(HudColumn column) : HudElementView
{
    private readonly BountyTrackerWidget _widget = new();

    internal override HudElement Element => HudElement.BountyTracker;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawSkin(spriteBatch, f.Skin, f.World, f.ViewportWidth, column.BountyTrackerTop(f.World, f.ViewportWidth));

    internal override void DrawGeometry(in HudFrame f) =>
        _widget.DrawGeometry(f.Geometry, f.World, f.ViewportWidth, column.BountyTrackerTop(f.World, f.ViewportWidth));

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawText(spriteBatch, f.Font, f.World, f.ViewportWidth, column.BountyTrackerTop(f.World, f.ViewportWidth));
}
