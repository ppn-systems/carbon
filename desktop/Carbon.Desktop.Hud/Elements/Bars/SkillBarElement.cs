// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>Class skill bar (right edge), under the minimap/clock column and the status strip.</summary>
public sealed class SkillBarElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly IWorldCombatView _combat;
    private readonly SkillBarWidget _skillBar;

    internal SkillBarElement(HudSurface surface, SkillBarWidget skillBar, IWorldCombatView combat)
    {
        _combat = combat;
        _surface = surface;
        _skillBar = skillBar;
    }

    private ushort _hoveredSkill; // found by the geometry pass, described by the text pass

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        _skillBar.DrawSkin(spriteBatch, f.Skin, _combat, f.ViewportWidth, f.ViewportHeight, f.AnimTime, _surface.Settings.Display.ReduceMotion, hideBar: _surface.State.IsBuildPaletteShown, reduceFlashes: _surface.Settings.Display.ReduceFlashes);

    internal override void DrawGeometry(in HudFrame f) =>
        _hoveredSkill = _skillBar.DrawGeometry(f.Geometry, _combat, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, hideBar: _surface.State.IsBuildPaletteShown, rings: _surface.QualityInUse != GraphicsQuality.Low);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _skillBar.DrawText(spriteBatch, f.Fonts, _combat, f.ViewportWidth, f.ViewportHeight, _hoveredSkill, hideBar: _surface.State.IsBuildPaletteShown);

    internal override PlateKind HitPlate(Vector2 mouse, int windowWidth, int windowHeight) =>
        this.IsOverSkillBar(_combat, mouse, windowWidth, windowHeight) ? PlateKind.Plate : PlateKind.None;

    /// <summary>Gets whether <paramref name="mousePos"/> is on the drawn plate, on a slot or beside one.</summary>
    public bool IsOverSkillBar(IWorldCombatView combat, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(combat);
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_surface.State.IsVisible || _surface.State.IsBuildPaletteShown || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        Span<ushort> equipped = stackalloc ushort[HudBarLayout.SkillBarSlotCount];
        int shown = SkillBarSlots.CountShown(combat, equipped);
        return shown > 0 && HudBarLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, shown).Contains(mousePos);
    }

    /// <summary>Hit-tests screen-space coordinates against the 5-slot active skill bar above vitals.</summary>
    public bool TryHitTestSkill(IWorldCombatView combat, Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort skillId)
    {
        ArgumentNullException.ThrowIfNull(combat);
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        skillId = 0;
        return _surface.State.IsVisible && viewportWidth > 0 && viewportHeight > 0 &&
            _skillBar.TryHitTestSkill(combat, mousePos, viewportWidth, viewportHeight, out skillId, hideBar: _surface.State.IsBuildPaletteShown);
    }
}
