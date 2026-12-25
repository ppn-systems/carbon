// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration;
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
        Span<float> heights = stackalloc float[CharacterMarks.MaxPins];
        for (int i = 0; i < _widget.Count; i++)
        {
            heights[i] = _widget.FullHeight(i);
        }

        column.Fit.SetPins(heights[.._widget.Count]);
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawSkin(spriteBatch, f.Skin, f.Font, column.Arrange(f.World, f.ViewportWidth, f.ViewportHeight), f.BackgroundMouse, f.ViewportWidth, column.PinnedTrackerTop(f.World, f.ViewportWidth));

    internal override void DrawGeometry(in HudFrame f) =>
        _widget.DrawGeometry(f.Geometry, f.Art, column.Arrange(f.World, f.ViewportWidth, f.ViewportHeight), f.ViewportWidth, column.PinnedTrackerTop(f.World, f.ViewportWidth), f.AnimTime, surface.QualityInUse);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawText(spriteBatch, f.Font, column.Arrange(f.World, f.ViewportWidth, f.ViewportHeight), f.ViewportWidth, column.PinnedTrackerTop(f.World, f.ViewportWidth));
}
