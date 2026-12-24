// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Character;
using Carbon.Graphics.Batching.Sprites;

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
namespace Carbon.Desktop.Hud.Elements;

/// <summary>Class skill bar (right edge), under the minimap/clock column and the status strip.</summary>
public sealed class SkillBarElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly SkillBarWidget _skillBar;
    private readonly HudColumn _column;

    internal SkillBarElement(HudSurface surface, SkillBarWidget skillBar, HudColumn column)
    {
        _surface = surface;
        _skillBar = skillBar;
        _column = column;
    }

    private ushort _hoveredSkill; // found by the geometry pass, described by the text pass

    internal override HudElement Element => HudElement.SkillBar;

    // After the status strip in the prepare order: the skill bar starts under its last row.
    internal override void Prepare(in HudStep step) => _ = this.FitUnderColumn(step.ViewportWidth);

    /// <summary>Keeps the bar under the minimap/clock column and the status strip; always returns <see langword="true"/>.</summary>
    private bool FitUnderColumn(int viewportWidth)
    {
        _skillBar.MinTop = HudLayout.GetSkillBarMinTop(viewportWidth, _surface.Settings.ShowMinimap, _column.StatusRows, _column.Inset);
        return true;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        _skillBar.KeyLabels = _surface.Settings.SkillKeybinds;
        _skillBar.DrawSkin(spriteBatch, f.Skin, f.World, f.ViewportWidth, f.ViewportHeight, hideBar: _surface.State.IsBuildPaletteShown);
    }

    internal override void DrawGeometry(in HudFrame f) =>
        _hoveredSkill = _skillBar.DrawGeometry(f.Geometry, f.World, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, hideBar: _surface.State.IsBuildPaletteShown);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _skillBar.DrawText(spriteBatch, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight, _hoveredSkill, hideBar: _surface.State.IsBuildPaletteShown);

    /// <summary>Hit-tests screen-space coordinates against the 5-slot active skill bar above vitals.</summary>
    public bool TryHitTestSkill(IWorldReadModel world, Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort skillId)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        skillId = 0;
        return _surface.State.IsVisible && viewportWidth > 0 && viewportHeight > 0 &&
            this.FitUnderColumn(viewportWidth) &&
            _skillBar.TryHitTestSkill(world, mousePos, viewportWidth, viewportHeight, out skillId, hideBar: _surface.State.IsBuildPaletteShown);
    }
}
