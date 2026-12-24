// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Character;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Class skill bar (right edge), under the minimap/clock column and the status strip.</summary>
internal sealed class SkillBarElement(HudSurface surface, SkillBarWidget skillBar, HudColumn column) : HudElementView
{
    private ushort _hoveredSkill; // found by the geometry pass, described by the text pass

    internal override HudElement Element => HudElement.SkillBar;

    // After the status strip in the prepare order: the skill bar starts under its last row.
    internal override void Prepare(in HudStep step) => this.FitUnderColumn(step.ViewportWidth);

    public void FitUnderColumn(int viewportWidth) =>
        skillBar.MinTop = HudLayout.GetSkillBarMinTop(viewportWidth, surface.Settings.ShowMinimap, column.StatusRows, column.Inset);

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        skillBar.KeyLabels = surface.Settings.SkillKeybinds;
        skillBar.DrawSkin(spriteBatch, f.Skin, f.World, f.ViewportWidth, f.ViewportHeight, hideBar: surface.State.IsBuildPaletteShown);
    }

    internal override void DrawGeometry(in HudFrame f) =>
        _hoveredSkill = skillBar.DrawGeometry(f.Geometry, f.World, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, hideBar: surface.State.IsBuildPaletteShown);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        skillBar.DrawText(spriteBatch, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight, _hoveredSkill, hideBar: surface.State.IsBuildPaletteShown);
}
