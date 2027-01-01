// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Status.StatusEffects;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Bars;

/// <summary>The top-right status effect strip and its details panel (ADR-029).</summary>
public sealed class StatusEffectsElement : ElementView
{
    private readonly HudSurface _surface;
    private readonly IWorldCombatView _combat;
    private readonly StatusEffectStripWidget _strip;

    internal StatusEffectsElement(HudSurface surface, StatusEffectStripWidget strip, IWorldCombatView combat)
    {
        _combat = combat;
        _surface = surface;
        _strip = strip;
    }

    internal override void Prepare(in ElementStep step)
    {
        // The death screen goes on top (ADR-031): while dead the _strip draws nothing and takes no clicks.
        _strip.IsSuppressed = (_surface.State.DeathPreview ?? _combat.Death.View) is not null;
        _strip.ShowMinimap = _surface.Settings.Display.ShowMinimap;
        _strip.Prepare(_combat, step.Fonts!.Ui, step.BackgroundMouse, step.ViewportWidth);
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f) => _strip.DrawSkin(spriteBatch, f.Skin, _combat, f.ViewportWidth);

    internal override void DrawGeometry(in ElementFrame f) => _strip.DrawGeometry(f.Geometry, _combat, f.Art, f.ViewportWidth);

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f) => _strip.DrawText(spriteBatch, f.Fonts, _combat, f.ViewportWidth);

    internal override PlateKind HitPlate(Vector2 mouse, int windowWidth, int windowHeight) =>
        this.IsOverStatusStrip(_combat, mouse, windowWidth) ? PlateKind.Plate : PlateKind.None;

    /// <summary>Gets a value indicating whether the status effect details panel is open (ADR-029).</summary>
    public bool IsStatusEffectDetailsOpen => _strip.IsPanelOpen;

    /// <summary>
    /// Routes a left click to the top-right status strip: an icon opens its details, and any click closes an open panel.
    /// </summary>
    /// <returns>Whether the _strip consumed the click.</returns>
    public bool TryHandleStatusStripClick(IWorldCombatView combat, Vector2 mouseScreenPos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(combat);
        (mouseScreenPos, viewportWidth) = _surface.ToCanvas(mouseScreenPos, viewportWidth);
        _strip.ShowMinimap = _surface.Settings.Display.ShowMinimap;
        return _strip.HandleClick(mouseScreenPos, combat.LocalStatusEffects, viewportWidth);
    }

    /// <summary>Gets whether <paramref name="mouseScreenPos"/> is over a status icon or the open details panel.</summary>
    public bool IsOverStatusStrip(IWorldCombatView combat, Vector2 mouseScreenPos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(combat);
        (mouseScreenPos, viewportWidth) = _surface.ToCanvas(mouseScreenPos, viewportWidth);
        _strip.ShowMinimap = _surface.Settings.Display.ShowMinimap;
        return _strip.IsOver(mouseScreenPos, combat.LocalStatusEffects, viewportWidth);
    }

    /// <summary>Gets the window-pixel centre of status icon <paramref name="index"/> (screenshot previews).</summary>
    public Vector2 IconCenter(int index, int windowWidth)
    {
        (_, int width) = _surface.ToCanvas(Vector2.Zero, windowWidth);
        RectangleF icon = StatusEffectStripLayout.Icon(index, width, _surface.Settings.Display.ShowMinimap, _strip.ColumnInset);
        return _surface.Resources.UiScale.ToWindow(new Vector2(icon.X + (icon.Width * 0.5f), icon.Y + (icon.Height * 0.5f)));
    }

    /// <summary>Opens the details of <paramref name="effectId"/> (screenshot previews).</summary>
    public void OpenDetails(ushort effectId) => _strip.Open(effectId);

    /// <summary>Closes the status effect details panel; returns whether it was open (Esc).</summary>
    public bool CloseStatusEffectDetails() => _strip.Close();
}
