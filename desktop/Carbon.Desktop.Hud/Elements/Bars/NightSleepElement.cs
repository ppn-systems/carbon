// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Days;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Status.Sleep;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>Sleeping the night through, on the glass while the player lies in bed (ADR-200 D5).</summary>
public sealed class NightSleepElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly NightSleepWidget _widget = new();

    internal NightSleepElement(HudSurface surface) => _surface = surface;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawSkin(
            spriteBatch, f.Skin, f.Font, f.World.Pose.Sleep.Night.State, f.ViewportWidth, f.ViewportHeight,
            f.BackgroundMouse, _surface.State.PointerDown);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawText(spriteBatch, f.Fonts.Ui, f.World.Pose.Sleep.Night.State, f.ViewportWidth, f.ViewportHeight);

    internal override PlateKind HitPlate(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight) =>
        this.IsOnButton(world, mouse, windowWidth, windowHeight) ? PlateKind.Plate : PlateKind.None;

    /// <summary>Handles a click on the button; returns <see langword="true"/> when it took the click.</summary>
    public bool HandleClick(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!_surface.State.IsVisible || _surface.State.Windows.HasOpen || !this.IsOnButton(world, mouse, windowWidth, windowHeight))
        {
            return false;
        }

        _ = world.Pose.Sleep.TrySleep();
        return true;
    }

    private bool IsOnButton(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight)
    {
        if (world.Pose.Sleep.Night.State != NightSleepState.Offered)
        {
            return false;
        }

        (Vector2 point, int width) = _surface.ToCanvas(mouse, windowWidth);
        (Vector2 size, _) = _surface.ToCanvas(new Vector2(windowWidth, windowHeight), windowWidth);
        return NightSleepLayout.Plate(width, (int)size.Y).Contains(point);
    }
}
