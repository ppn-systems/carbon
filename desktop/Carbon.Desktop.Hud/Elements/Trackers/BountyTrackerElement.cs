// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Activities.Bounties;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>Compact tracker below the right-hand column showing active daily bounties (ADR-077).</summary>
internal sealed class BountyTrackerElement(HudColumn column, IWorldCombatView combat, IWorldInventoryView inventory, IBountySession bounties, IWorldTerrainView terrain) : HudElementView
{
    private readonly BountyTrackerWidget _widget = new();

    internal override void Prepare(in HudStep step) => column.Fit.SetBounties(_widget.Prepare(combat, inventory, bounties,
        step.Fonts!.Ui));

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        HudColumnFit fit = column.Arrange(terrain.Treasure, terrain.WorldBoss, f.ViewportWidth, f.ViewportHeight);
        _widget.DrawSkin(spriteBatch, f.Skin, bounties, fit, f.ViewportWidth);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        HudColumnFit fit = column.Arrange(terrain.Treasure, terrain.WorldBoss, f.ViewportWidth, f.ViewportHeight);
        _widget.DrawText(spriteBatch, f.Font, bounties, fit, f.ViewportWidth);
        column.DrawMore(spriteBatch, f.Font, f.ViewportWidth);
    }
}
