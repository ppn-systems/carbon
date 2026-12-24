// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Inventory;
using Carbon.Graphics.Batching.Sprites;

using System.Numerics;
namespace Carbon.Desktop.Hud.Elements;

/// <summary>Vitals and the nine-slot hotbar (bottom centre).</summary>
public sealed class HotbarElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly HotbarWidget _hotbar;

    internal HotbarElement(HudSurface surface, HotbarWidget hotbar)
    {
        _surface = surface;
        _hotbar = hotbar;
    }

    private int _hoveredSlot = -1; // found by the geometry pass, labelled by the text pass

    internal override HudElement Element => HudElement.Hotbar;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        _hotbar.DrawSkin(spriteBatch, f.Skin, f.World, f.ViewportWidth, f.ViewportHeight, hideHotbarSlots: _surface.State.IsBuildPaletteShown);

    internal override void DrawGeometry(in HudFrame f) =>
        _hoveredSlot = _hotbar.DrawGeometry(f.Geometry, f.World, f.World, f.Art, f.Feedback, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, f.AnimTime, hideHotbarSlots: _surface.State.IsBuildPaletteShown, quality: _surface.Settings.EffectiveGraphicsQuality);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _hotbar.DrawText(spriteBatch, f.Fonts, f.World, f.World, f.ViewportWidth, f.ViewportHeight, _hoveredSlot, hideHotbarSlots: _surface.State.IsBuildPaletteShown);

    /// <summary>Hit-tests screen-space pointer coordinates against the 9 _hotbar slots.</summary>
    public bool TryHitTestHotbar(Vector2 mousePos, int viewportWidth, int viewportHeight, out byte slotIndex)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        slotIndex = 0;
        return _surface.State.IsVisible && !_surface.State.IsBuildPaletteShown && viewportWidth > 0 && viewportHeight > 0 &&
            _hotbar.TryHitTestHotbar(mousePos, viewportWidth, viewportHeight, out slotIndex);
    }
}
