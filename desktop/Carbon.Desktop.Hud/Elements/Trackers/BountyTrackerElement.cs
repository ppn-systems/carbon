// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Activities.Bounties;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>Compact tracker below the right-hand column showing active daily bounties (ADR-077).</summary>
internal sealed class BountyTrackerElement(HudColumn column) : HudElementView
{
    private readonly BountyTrackerWidget _widget = new();

    internal override void Prepare(in HudStep step) => column.Fit.SetBounties(_widget.Prepare(step.World, step.World, step.World.Bounties,
        step.Fonts!.Ui));

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        HudColumnFit fit = column.Arrange(f.World.Treasure, f.World.WorldBoss, f.ViewportWidth, f.ViewportHeight);
        _widget.DrawSkin(spriteBatch, f.Skin, f.World.Bounties, fit, f.ViewportWidth);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        HudColumnFit fit = column.Arrange(f.World.Treasure, f.World.WorldBoss, f.ViewportWidth, f.ViewportHeight);
        _widget.DrawText(spriteBatch, f.Font, f.World.Bounties, fit, f.ViewportWidth);
        column.DrawMore(spriteBatch, f.Font, f.ViewportWidth);
    }
}
