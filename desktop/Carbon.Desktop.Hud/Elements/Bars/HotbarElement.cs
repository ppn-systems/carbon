// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>Vitals and the nine-slot hotbar (bottom centre).</summary>
public sealed class HotbarElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldCombatView _combat;
    private readonly HotbarWidget _hotbar;

    internal HotbarElement(HudSurface surface, HotbarWidget hotbar, IWorldInventoryView inventory, IWorldCombatView combat)
    {
        _inventory = inventory;
        _combat = combat;
        _surface = surface;
        _hotbar = hotbar;
    }

    private int _hoveredSlot = -1; // found by the geometry pass, labelled by the text pass

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        _hotbar.DrawSkin(spriteBatch, f.Skin, f.Fonts.NumericCaption, _combat, _inventory, f.ViewportWidth, f.ViewportHeight, f.AnimTime, hideHotbarSlots: _surface.State.IsBuildPaletteShown, mouseScreenPos: f.BackgroundMouse);

    internal override void DrawGeometry(in HudFrame f)
    {
        UiSettings settings = _surface.Settings;
        _hoveredSlot = _hotbar.DrawGeometry(f.Geometry, _combat, _inventory, f.Art, f.Feedback, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, f.AnimTime, hideHotbarSlots: _surface.State.IsBuildPaletteShown, quality: ForgeSheen.QualityFor(settings.Display, _surface.QualityInUse), extras: _surface.QualityInUse != GraphicsQuality.Low, reduceMotion: settings.Display.ReduceMotion, reduceFlashes: settings.Display.ReduceFlashes, lowHealth: _surface.LowHealth.Alpha);
        if (!_surface.State.IsBuildPaletteShown)
        {
            this.DrawPotionCooldown(in f);
        }
    }

    // The same veil as a skill's cooldown, over every slot the wait holds back.
    private void DrawPotionCooldown(in HudFrame f)
    {
        float remaining = _combat.Waits.Cooldown(ItemUseRules.PotionWaitId);
        if (remaining <= 0f)
        {
            return;
        }

        float share = Math.Clamp(remaining / ConsumableCooldown.PotionSeconds, 0f, 1f);
        for (int i = 0; i < PlayerInventoryLayout.HotbarCount; i++)
        {
            if (!ItemUseRules.WaitsForPotionCooldown(_inventory, _inventory.GetInventorySlot(i).ItemId))
            {
                continue;
            }

            RectangleF slot = SlotRect(i, _inventory.SelectedHotbarSlot, f.ViewportWidth, f.ViewportHeight);
            CooldownSweep.Draw(f.Geometry, new RectangleF(slot.X + 1f, slot.Y + 1f, slot.Width - 2f, slot.Height - 2f), share, UiPalette.CooldownVeil, UiPalette.CooldownHand);
        }
    }

    /// <summary>Gets where the hotbar widget draws slot <paramref name="index"/>; the selected slot sits higher.</summary>
    internal static RectangleF SlotRect(int index, int selected, int viewportWidth, int viewportHeight) =>
        HotbarWidget.SlotRect(index, selected, viewportWidth, viewportHeight);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _hotbar.DrawText(spriteBatch, f.Skin, f.Fonts, _combat, _inventory, f.ViewportWidth, f.ViewportHeight, hideHotbarSlots: _surface.State.IsBuildPaletteShown);

    /// <summary>Draws the hovered slot's item card over the whole HUD.</summary>
    internal void DrawCard(in HudWindowFrame frame) =>
        _hotbar.DrawCard(in frame, _inventory, _surface.State.IsBuildPaletteShown ? -1 : _hoveredSlot);

    internal override PlateKind HitPlate(Vector2 mouse, int windowWidth, int windowHeight) =>
        this.IsOverHotbar(mouse, windowWidth, windowHeight) ? PlateKind.Slots : PlateKind.None;

    /// <summary>Gets whether <paramref name="mousePos"/> is on the drawn plate, on a slot or between slots.</summary>
    public bool IsOverHotbar(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && !_surface.State.IsBuildPaletteShown && viewportWidth > 0 && viewportHeight > 0 &&
            HotbarWidget.PlateRect(viewportWidth, viewportHeight).Contains(mousePos);
    }

    /// <summary>Hit-tests screen-space pointer coordinates against the 9 _hotbar slots.</summary>
    public bool TryHitTestHotbar(Vector2 mousePos, int viewportWidth, int viewportHeight, out byte slotIndex)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        slotIndex = 0;
        return _surface.State.IsVisible && !_surface.State.IsBuildPaletteShown && viewportWidth > 0 && viewportHeight > 0 &&
            _hotbar.TryHitTestHotbar(mousePos, viewportWidth, viewportHeight, out slotIndex);
    }
}
