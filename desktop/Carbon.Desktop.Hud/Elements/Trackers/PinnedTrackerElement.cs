// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Crafting.Recipes;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>The pinned recipes, under the quest card.</summary>
internal sealed class PinnedTrackerElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly HudColumn _column;
    private readonly ToastFeedWidget _feed;
    private readonly PinnedCards _cards;
    private readonly IWorldEconomyView _economy;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldTerrainView _terrain;
    private readonly PinnedTrackerWidget _widget;

    public PinnedTrackerElement(HudSurface surface, HudColumn column, ToastFeedWidget feed, IWorldEconomyView economy, IWorldInventoryView inventory, IWorldTerrainView terrain)
    {
        _economy = economy;
        _inventory = inventory;
        _terrain = terrain;
        _surface = surface;
        _column = column;
        _feed = feed;
        _cards = new PinnedCards(surface.State.Marks);
        _widget = new PinnedTrackerWidget(_cards);
    }

    internal override void Step(in HudStep step)
    {
        _cards.Fade(step.FrameDt);
        _cards.Step(_economy, _inventory, _feed);
        Span<float> heights = stackalloc float[CharacterMarks.MaxPins];
        for (int i = 0; i < _cards.Count; i++)
        {
            heights[i] = _widget.FullHeight(i);
        }

        _column.Fit.SetPins(heights[.._cards.Count]);
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawSkin(spriteBatch, f.Skin, f.Font, _column.Arrange(_terrain.Treasure, _terrain.WorldBoss, f.ViewportWidth, f.ViewportHeight),
            f.BackgroundMouse, f.ViewportWidth, _column.PinnedTrackerTop(_terrain.Treasure, _terrain.WorldBoss, f.ViewportWidth),
                _surface.Settings.Display.ReduceFlashes);

    internal override void DrawGeometry(in HudFrame f) =>
        _widget.DrawGeometry(f.Geometry, f.Art, _column.Arrange(_terrain.Treasure, _terrain.WorldBoss, f.ViewportWidth, f.ViewportHeight),
            f.ViewportWidth, _column.PinnedTrackerTop(_terrain.Treasure, _terrain.WorldBoss, f.ViewportWidth), f.AnimTime, _surface.QualityInUse);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawText(spriteBatch, f.Font, _column.Arrange(_terrain.Treasure, _terrain.WorldBoss, f.ViewportWidth, f.ViewportHeight),
            f.ViewportWidth, _column.PinnedTrackerTop(_terrain.Treasure, _terrain.WorldBoss, f.ViewportWidth));
}
