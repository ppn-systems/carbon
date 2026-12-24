// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Graphics.Batching.Sprites;

using System.Numerics;
using Carbon.Desktop.VectorArt.Items;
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

    internal override void DrawGeometry(in HudFrame f)
    {
        _hoveredSlot = _hotbar.DrawGeometry(f.Geometry, f.World, f.World, f.Art, f.Feedback, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, f.AnimTime, hideHotbarSlots: _surface.State.IsBuildPaletteShown, quality: ForgeSheen.QualityFor(_surface.Settings));
        if (!_surface.State.IsBuildPaletteShown)
        {
            DrawPotionCooldown(in f);
        }
    }

    // The same dim and falling veil as a skill's cooldown, over every slot the wait holds back.
    private static void DrawPotionCooldown(in HudFrame f)
    {
        float remaining = f.World.GetSkillCooldown(ItemUseRules.PotionWaitId);
        if (remaining <= 0f)
        {
            return;
        }

        float share = Math.Clamp(remaining / ConsumableCooldown.PotionSeconds, 0f, 1f);
        for (int i = 0; i < PlayerInventoryLayout.HotbarCount; i++)
        {
            if (!ItemUseRules.WaitsForPotionCooldown(f.World, f.World.GetInventorySlot(i).ItemId))
            {
                continue;
            }

            RectangleF slot = SlotRect(i, f.World.SelectedHotbarSlot, f.ViewportWidth, f.ViewportHeight);
            float inner = slot.Height - 4f;
            f.Geometry.FillRectangle(new RectangleF(slot.X + 2f, slot.Y + 2f, inner, inner), UiPalette.CooldownDim);
            f.Geometry.FillRectangle(new RectangleF(slot.X + 2f, slot.Bottom - 2f - (inner * share), inner, inner * share), UiPalette.CooldownVeil);
        }
    }

    /// <summary>Gets where the hotbar widget draws slot <paramref name="index"/>; the selected slot sits 3 px higher.</summary>
    internal static RectangleF SlotRect(int index, int selected, int viewportWidth, int viewportHeight)
    {
        const float Gap = 5f;
        float total = (PlayerInventoryLayout.HotbarCount * HotbarWidget.SlotSize) + ((PlayerInventoryLayout.HotbarCount - 1) * Gap);
        float x = MathF.Floor((viewportWidth - total) * 0.5f) + (index * (HotbarWidget.SlotSize + Gap));
        float y = viewportHeight - HotbarWidget.SlotSize - 16f - (index == selected ? 3f : 0f);
        return new RectangleF(x, y, HotbarWidget.SlotSize, HotbarWidget.SlotSize);
    }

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
