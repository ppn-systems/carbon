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
    private readonly IWorldCombatView _combat;
    private readonly NightSleepWidget _widget = new();

    internal NightSleepElement(HudSurface surface, IWorldCombatView combat)
    {
        _surface = surface;
        _combat = combat;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawSkin(
            spriteBatch, f.Skin, f.Font, _combat.Pose.Sleep.Night.State, f.ViewportWidth, f.ViewportHeight,
            f.BackgroundMouse, _surface.State.PointerDown);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawText(spriteBatch, f.Fonts.Ui, _combat.Pose.Sleep.Night.State, f.ViewportWidth, f.ViewportHeight);

    internal override PlateKind HitPlate(Vector2 mouse, int windowWidth, int windowHeight) =>
        this.IsOnButton(_combat.Pose, mouse, windowWidth, windowHeight) ? PlateKind.Plate : PlateKind.None;

    /// <summary>Handles a click on the button; returns <see langword="true"/> when it took the click.</summary>
    public bool HandleClick(IHeroPose pose, Vector2 mouse, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(pose);
        if (!_surface.State.IsVisible || _surface.State.Windows.HasOpen || !this.IsOnButton(pose, mouse, windowWidth, windowHeight))
        {
            return false;
        }

        _ = pose.Sleep.TrySleep();
        return true;
    }

    private bool IsOnButton(IHeroPose pose, Vector2 mouse, int windowWidth, int windowHeight)
    {
        if (pose.Sleep.Night.State != NightSleepState.Offered)
        {
            return false;
        }

        (Vector2 point, int width) = _surface.ToCanvas(mouse, windowWidth);
        (Vector2 size, _) = _surface.ToCanvas(new Vector2(windowWidth, windowHeight), windowWidth);
        return NightSleepLayout.Plate(width, (int)size.Y).Contains(point);
    }
}
