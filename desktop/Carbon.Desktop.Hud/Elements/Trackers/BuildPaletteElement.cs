// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Build;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>Architect Build Palette bar above the hotbar (<c>[B]</c>, ADR-046).</summary>
public sealed class BuildPaletteElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldConstructionView _construction;
    private readonly IWorldCombatView _combat;
    private readonly BuildPaletteWidget _palette;

    internal BuildPaletteElement(HudSurface surface, BuildPaletteWidget palette, IWorldInventoryView inventory, IWorldConstructionView construction, IWorldCombatView combat)
    {
        _inventory = inventory;
        _construction = construction;
        _combat = combat;
        _surface = surface;
        _palette = palette;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (_surface.State.IsBuildPaletteShown)
        {
            _palette.DrawSkin(spriteBatch, f.Skin, _construction, _inventory, _surface.State.BuildPalette, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, _combat.IsLocalPlayerCreative, f.AnimTime, _surface.State.Windows.Transition.ReduceMotion);
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (_surface.State.IsBuildPaletteShown)
        {
            _palette.DrawGeometry(f.Geometry, f.Art, _surface.State.BuildPalette, f.ViewportWidth, f.ViewportHeight);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (_surface.State.IsBuildPaletteShown)
        {
            _palette.DrawText(spriteBatch, f.Fonts.Ui, _inventory, _surface.State.BuildPalette, f.ViewportWidth, f.ViewportHeight);
        }
    }

    internal override PlateKind HitPlate(Vector2 mouse, int windowWidth, int windowHeight) =>
        this.IsOverBuildPalette(mouse, windowWidth, windowHeight) ? PlateKind.Plate : PlateKind.None;

    /// <summary>Returns whether <paramref name="mousePos"/> lies inside the open Architect Build Palette.</summary>
    public bool IsOverBuildPalette(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && !_surface.State.Windows.HasOpen &&
            _palette.ContainsPoint(mousePos, _surface.State.BuildPalette, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests and applies clicks inside the Architect Build Palette.</summary>
    public bool TryHandleBuildPaletteClick(IWorldConstructionView construction, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(construction);
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && !_surface.State.Windows.HasOpen &&
            _palette.TryHandleClick(mousePos, construction, _surface.State.BuildPalette, viewportWidth, viewportHeight);
    }

    /// <summary>Turns the palette's page when the wheel is over it.</summary>
    public bool TryHandleBuildPaletteWheel(IWorldConstructionView construction, Vector2 mousePos, int notches, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(construction);
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && !_surface.State.Windows.HasOpen &&
            _palette.TryHandleWheel(mousePos, notches, construction, _surface.State.BuildPalette, viewportWidth, viewportHeight);
    }
}
