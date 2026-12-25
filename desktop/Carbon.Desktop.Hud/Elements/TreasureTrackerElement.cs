// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Treasure;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The running treasure hunt (ADR-088).</summary>
internal sealed class TreasureTrackerElement(HudSurface surface, HudColumn column) : HudElementView
{
    private readonly TreasureTrackerWidget _widget = new();

    internal override HudElement Element => HudElement.TreasureTracker;

    internal override PlateKind HitPlate(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight)
    {
        (Vector2 point, int width) = surface.ToCanvas(mouse, windowWidth);
        return TreasureTrackerWidget.Covers(world.Treasure.View, width, column.TreasureTrackerTop(width), point)
            ? PlateKind.Plate
            : PlateKind.None;
    }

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
