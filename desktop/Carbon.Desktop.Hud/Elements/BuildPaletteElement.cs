// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Build;
using Carbon.Graphics.Batching.Sprites;

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
namespace Carbon.Desktop.Hud.Elements;

/// <summary>Architect Build Palette bar above the hotbar (<c>[B]</c>, ADR-046).</summary>
public sealed class BuildPaletteElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly BuildPaletteWidget _palette;

    internal BuildPaletteElement(HudSurface surface, BuildPaletteWidget palette)
    {
        _surface = surface;
        _palette = palette;
    }

    internal override HudElement Element => HudElement.BuildPalette;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (_surface.State.IsBuildPaletteShown)
        {
            _palette.DrawSkin(spriteBatch, f.Skin, f.World, f.World, _surface.State.BuildPalette, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, f.AnimTime, _surface.State.ModalTransition.ReduceMotion);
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
            _palette.DrawText(spriteBatch, f.Fonts.Ui, f.World, _surface.State.BuildPalette, f.ViewportWidth, f.ViewportHeight);
        }
    }

    internal override PlateKind HitPlate(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight) =>
        this.IsOverBuildPalette(mouse, windowWidth, windowHeight) ? PlateKind.Plate : PlateKind.None;

    /// <summary>Returns whether <paramref name="mousePos"/> lies inside the open Architect Build Palette.</summary>
    public bool IsOverBuildPalette(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && !_surface.State.HasActiveModal &&
            _palette.ContainsPoint(mousePos, _surface.State.BuildPalette, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests and applies clicks inside the Architect Build Palette.</summary>
    public bool TryHandleBuildPaletteClick(IWorldReadModel world, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && !_surface.State.HasActiveModal &&
            _palette.TryHandleClick(mousePos, world, _surface.State.BuildPalette, viewportWidth, viewportHeight);
    }

    /// <summary>Turns the palette's page when the wheel is over it.</summary>
    public bool TryHandleBuildPaletteWheel(IWorldReadModel world, Vector2 mousePos, int notches, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && !_surface.State.HasActiveModal &&
            _palette.TryHandleWheel(mousePos, notches, world, _surface.State.BuildPalette, viewportWidth, viewportHeight);
    }
}
