// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Inventory;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Vitals and the nine-slot hotbar (bottom centre).</summary>
internal sealed class HotbarElement(HudSurface surface, HotbarWidget hotbar) : HudElementView
{
    private int _hoveredSlot = -1; // found by the geometry pass, labelled by the text pass

    internal override HudElement Element => HudElement.Hotbar;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        hotbar.DrawSkin(spriteBatch, f.Skin, f.World, f.ViewportWidth, f.ViewportHeight, hideHotbarSlots: surface.State.IsBuildPaletteShown);

    internal override void DrawGeometry(in HudFrame f) =>
        _hoveredSlot = hotbar.DrawGeometry(f.Geometry, f.World, f.World, f.Art, f.Feedback, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, f.AnimTime, hideHotbarSlots: surface.State.IsBuildPaletteShown, quality: surface.Settings.EffectiveGraphicsQuality);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        hotbar.DrawText(spriteBatch, f.Fonts, f.World, f.World, f.ViewportWidth, f.ViewportHeight, _hoveredSlot, hideHotbarSlots: surface.State.IsBuildPaletteShown);
}
