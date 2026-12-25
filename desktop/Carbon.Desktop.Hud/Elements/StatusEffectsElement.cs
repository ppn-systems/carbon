// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.StatusEffects;
using Carbon.Graphics.Batching.Sprites;

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
namespace Carbon.Desktop.Hud.Elements;

/// <summary>The top-right status effect strip and its details panel (ADR-029).</summary>
public sealed class StatusEffectsElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly StatusEffectStripWidget _strip;

    internal StatusEffectsElement(HudSurface surface, StatusEffectStripWidget strip)
    {
        _surface = surface;
        _strip = strip;
    }

    internal override HudElement Element => HudElement.StatusEffects;

    internal override void Prepare(in HudStep step)
    {
        // The death screen goes on top (ADR-031): while dead the _strip draws nothing and takes no clicks.
        _strip.IsSuppressed = (_surface.State.DeathPreview ?? step.World.LocalDeath) is not null;
        _strip.ShowMinimap = _surface.Settings.Display.ShowMinimap;
        _strip.Prepare(step.World, step.Fonts!.Ui, step.BackgroundMouse, step.ViewportWidth);
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) => _strip.DrawSkin(spriteBatch, f.Skin, f.World, f.ViewportWidth);

    internal override void DrawGeometry(in HudFrame f) => _strip.DrawGeometry(f.Geometry, f.World, f.Art, f.ViewportWidth);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _strip.DrawText(spriteBatch, f.Fonts, f.World, f.ViewportWidth);

    internal override PlateKind HitPlate(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight) =>
        this.IsOverStatusStrip(world, mouse, windowWidth) ? PlateKind.Plate : PlateKind.None;

    /// <summary>Gets a value indicating whether the status effect details panel is open (ADR-029).</summary>
    public bool IsStatusEffectDetailsOpen => _strip.IsPanelOpen;

    /// <summary>
    /// Routes a left click to the top-right status strip: an icon opens its details, and any click closes an open panel.
    /// </summary>
    /// <returns>Whether the _strip consumed the click.</returns>
    public bool TryHandleStatusStripClick(IWorldReadModel world, Vector2 mouseScreenPos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mouseScreenPos, viewportWidth) = _surface.ToCanvas(mouseScreenPos, viewportWidth);
        _strip.ShowMinimap = _surface.Settings.Display.ShowMinimap;
        return _strip.HandleClick(mouseScreenPos, world.LocalStatusEffects, viewportWidth);
    }

    /// <summary>Gets whether <paramref name="mouseScreenPos"/> is over a status icon or the open details panel.</summary>
    public bool IsOverStatusStrip(IWorldReadModel world, Vector2 mouseScreenPos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mouseScreenPos, viewportWidth) = _surface.ToCanvas(mouseScreenPos, viewportWidth);
        _strip.ShowMinimap = _surface.Settings.Display.ShowMinimap;
        return _strip.IsOver(mouseScreenPos, world.LocalStatusEffects, viewportWidth);
    }

    /// <summary>Closes the status effect details panel; returns whether it was open (Esc).</summary>
    public bool CloseStatusEffectDetails() => _strip.Close();
}
