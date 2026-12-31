// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Activities.Treasure;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>The running treasure hunt (ADR-088).</summary>
internal sealed class TreasureTrackerElement(HudSurface surface, HudColumn column, IWorldTerrainView terrain) : HudElementView
{
    private readonly TreasureTrackerWidget _widget = new();

    internal override PlateKind HitPlate(Vector2 mouse, int windowWidth, int windowHeight)
    {
        (Vector2 point, int width) = surface.ToCanvas(mouse, windowWidth);
        return TreasureTrackerWidget.Covers(terrain.Treasure.View, width, column.TreasureTrackerTop(width), point)
            ? PlateKind.Plate
            : PlateKind.None;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (terrain.Treasure.View is { IsShown: true } card)
        {
            TreasureTrackerWidget.DrawSkin(spriteBatch, f.Skin, in card, f.ViewportWidth, column.TreasureTrackerTop(f.ViewportWidth), f.BackgroundMouse, surface.State.TreasureConfirmingGiveUp);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (terrain.Treasure.View is { IsShown: true } hunt)
        {
            _widget.DrawText(spriteBatch, f.Font, in hunt, f.ViewportWidth, column.TreasureTrackerTop(f.ViewportWidth), surface.State.TreasureConfirmingGiveUp);
        }
    }
}
