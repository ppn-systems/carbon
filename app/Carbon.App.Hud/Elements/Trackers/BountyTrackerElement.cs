// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Activities.Bounties;
using Carbon.App.Hud.Common.Frames;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Trackers;

/// <summary>Compact tracker below the right-hand column showing active daily bounties (ADR-077).</summary>
internal sealed class BountyTrackerElement(RightColumn column, IWorldCombatView combat, IWorldInventoryView inventory, IBountySession bounties, IWorldTerrainView terrain) : ElementView
{
    private readonly BountyTrackerWidget _widget = new();

    internal override void Prepare(in ElementStep step) => column.Fit.SetBounties(_widget.Prepare(combat, inventory, bounties,
        step.Fonts!.Ui));

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f)
    {
        RightColumnFit fit = column.Arrange(terrain.Treasure, terrain.WorldBoss, f.ViewportWidth, f.ViewportHeight);
        _widget.DrawSkin(spriteBatch, f.Skin, bounties, fit, f.ViewportWidth);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f)
    {
        RightColumnFit fit = column.Arrange(terrain.Treasure, terrain.WorldBoss, f.ViewportWidth, f.ViewportHeight);
        _widget.DrawText(spriteBatch, f.Font, bounties, fit, f.ViewportWidth);
        column.DrawMore(spriteBatch, f.Font, f.ViewportWidth);
    }
}
