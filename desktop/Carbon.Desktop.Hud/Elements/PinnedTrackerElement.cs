// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Crafting;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The pinned recipes, under the quest card.</summary>
internal sealed class PinnedTrackerElement(HudSurface surface, HudColumn column, ToastFeedWidget feed) : HudElementView
{
    private readonly PinnedTrackerWidget _widget = new(surface.State.Marks);

    internal override HudElement Element => HudElement.PinnedRecipes;

    internal override void Step(in HudStep step)
    {
        _widget.Step(step.World, feed);
        column.PinnedHeight = _widget.Height;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawSkin(spriteBatch, f.Skin, f.ViewportWidth, column.PinnedTrackerTop(f.World, f.ViewportWidth));

    internal override void DrawGeometry(in HudFrame f) =>
        _widget.DrawGeometry(f.Geometry, f.ViewportWidth, column.PinnedTrackerTop(f.World, f.ViewportWidth));

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth, column.PinnedTrackerTop(f.World, f.ViewportWidth));
}
