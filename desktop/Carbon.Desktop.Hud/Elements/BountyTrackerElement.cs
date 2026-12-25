// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Bounties;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Compact tracker below the right-hand column showing active daily bounties (ADR-077).</summary>
internal sealed class BountyTrackerElement(HudColumn column) : HudElementView
{
    private readonly BountyTrackerWidget _widget = new();
    private readonly HudColumnMoreNote _note = new();

    internal override HudElement Element => HudElement.BountyTracker;

    internal override void Step(in HudStep step) =>
        column.Fit.SetBounties(BountyTrackerWidget.Rows(step.World), step.World.AuthoritativeTimeHour is not null);

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        HudColumnFit fit = column.Arrange(f.World, f.ViewportWidth, f.ViewportHeight);
        _widget.DrawSkin(spriteBatch, f.Skin, f.World, fit, f.ViewportWidth);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        HudColumnFit fit = column.Arrange(f.World, f.ViewportWidth, f.ViewportHeight);
        _widget.DrawText(spriteBatch, f.Font, f.World, fit, f.ViewportWidth);
        _note.Draw(spriteBatch, f.Font, f.ViewportWidth, fit.NoteTop, fit.More);
    }
}
