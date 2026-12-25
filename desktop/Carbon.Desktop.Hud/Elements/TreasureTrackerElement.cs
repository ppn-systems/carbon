// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Treasure;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The running treasure hunt (ADR-088).</summary>
internal sealed class TreasureTrackerElement(HudSurface surface, HudColumn column) : HudElementView
{
    private readonly TreasureTrackerWidget _widget = new();

    internal override HudElement Element => HudElement.TreasureTracker;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (f.World.Treasure.View is { IsShown: true } card)
        {
            TreasureTrackerWidget.DrawSkin(spriteBatch, f.Skin, in card, f.ViewportWidth, column.TreasureTrackerTop(f.ViewportWidth), f.BackgroundMouse, surface.State.TreasureConfirmingGiveUp);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (f.World.Treasure.View is { IsShown: true } hunt)
        {
            _widget.DrawText(spriteBatch, f.Font, in hunt, f.ViewportWidth, column.TreasureTrackerTop(f.ViewportWidth), surface.State.TreasureConfirmingGiveUp);
        }
    }
}
