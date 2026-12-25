// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Bounties;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Compact tracker below the right-hand column showing active daily bounties (ADR-077).</summary>
internal sealed class BountyTrackerElement(HudColumn column) : HudElementView
{
    private readonly BountyTrackerWidget _widget = new();

    internal override HudElement Element => HudElement.BountyTracker;

    internal override void Prepare(in HudStep step) => column.Fit.SetBounties(_widget.Prepare(step.World, step.Fonts!.Ui));

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        HudColumnFit fit = column.Arrange(f.World, f.ViewportWidth, f.ViewportHeight);
        _widget.DrawSkin(spriteBatch, f.Skin, f.World, fit, f.ViewportWidth);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        HudColumnFit fit = column.Arrange(f.World, f.ViewportWidth, f.ViewportHeight);
        _widget.DrawText(spriteBatch, f.Font, f.World, fit, f.ViewportWidth);
        column.DrawMore(spriteBatch, f.Font, f.ViewportWidth);
    }
}
