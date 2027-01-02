// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.App.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using static Carbon.App.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.App.Hud.Crafting.Forge;

/// <summary>Draws the forge window around its shown tab: the frame, the tabs, the gear grid and the card under the pointer.</summary>
internal sealed class ForgeWindowPainter
{
    internal ForgeWindowPainter(ItemCardFactory cards) => _card = cards.Card();

    private static readonly string[] s_tabKeys = ["enchanting.tab.enhance", "enchanting.tab.enchant", "forge.socket.tab", "forge.combine.tab"];

    private const float MarkSize = 6f;

    private readonly UiTabStrip _strip = new();
    private readonly ItemCardPopup _card;
    private readonly UiGlyphQueue _signs = new();

    public void DrawSkin(in ForgeFrame frame, ForgeTab shownTab, ForgeGearList gear, IForgeTab shown, bool combineReady)
    {
        ForgeContext forge = frame.Forge;
        RectangleF window = GetWindowRect(forge.Ox, forge.Oy);
        RectangleF close = GetCloseButtonRect(forge.Ox, forge.Oy);
        UiWindowFrame.Draw(frame.Window.SpriteBatch, frame.Window.Skin, in window, UiButton.Resolve(in close, frame.Window.Mouse, frame.PointerDown));
        _strip.Draw(
            frame.Window.SpriteBatch, frame.Window.Skin, GetTabsRect(forge.Ox, forge.Oy), TabCount, (int)shownTab, frame.Window.AnimTime, frame.Window.ReduceMotion);
        // A small mark on the combine tab while the bag holds something to combine (ADR-226).
        if (combineReady)
        {
            RectangleF tab = GetTabRect(forge.Ox, forge.Oy, (int)ForgeTab.Combine);
            frame.Window.Skin.DrawFill(
                frame.Window.SpriteBatch, new RectangleF(tab.Right - (MarkSize * 2f), tab.Y + MarkSize, MarkSize, MarkSize), UiPalette.Ember);
        }

        if (!shown.WholeWidth)
        {
            gear.DrawSkin(in frame);
            UiSurface.DrawCard(frame.Window.SpriteBatch, frame.Window.Skin, GetDetailCardRect(forge.Ox, forge.Oy));
        }

        shown.DrawSkin(in frame);
    }

    public static void DrawGeometry(in ForgeFrame frame, ForgeGearList gear, IForgeTab shown)
    {
        UiWindowFrame.DrawCloseGlyph(frame.Window.Geometry, GetWindowRect(frame.Forge.Ox, frame.Forge.Oy));
        if (!shown.WholeWidth)
        {
            gear.DrawGeometry(in frame);
        }

        shown.DrawGeometry(in frame);
    }

    public void DrawText(in ForgeFrame frame, ForgeTab shownTab, ForgeGearList gear, IForgeTab shown)
    {
        ForgeContext forge = frame.Forge;
        if (!shown.WholeWidth)
        {
            gear.DrawCellText(in frame);
        }

        shown.DrawCellText(in frame);
        UiWindowFrame.DrawTitle(
            frame.Window.SpriteBatch,
            frame.Window.Font,
            GameText.Get("forge.title"),
            forge.Ox + UiMetrics.WindowInset,
            forge.Oy,
            frame.HeaderRight - forge.Ox - (UiMetrics.WindowInset * 2f));
        for (int tab = 0; tab < TabCount; tab++)
        {
            UiTabStrip.DrawText(
                frame.Window.SpriteBatch, frame.Window.Font, GameText.Get(s_tabKeys[tab]), GetTabsRect(forge.Ox, forge.Oy), tab, TabCount, tab == (int)shownTab);
        }

        if (!shown.WholeWidth)
        {
            gear.DrawText(in frame);
        }

        shown.DrawText(in frame, _signs);
        _signs.Draw(frame.Window.SpriteBatch, frame.Window.Skin);
    }

    /// <summary>Draws the card of the item under the pointer, on top of the window.</summary>
    public void DrawCard(in ForgeFrame frame, ForgeGearList gear, IForgeTab shown)
    {
        if (frame.Window.Mouse is not { } mouse)
        {
            _card.Hide();
            return;
        }

        ForgeContext forge = frame.Forge;
        WindowFrame window = frame.Window;
        RectangleF stage = GetStageRect(forge.Ox, forge.Oy);
        if (TryGearHover(mouse, in forge, gear, shown, out ItemSlot item, out RectangleF anchor) ||
            shown.TryHover(mouse, in forge, out item, out anchor))
        {
            _card.Render(window.CardSurface, in item, in anchor);
        }
        else if (!shown.WholeWidth && forge.Slot >= 0 && stage.Contains(mouse))
        {
            _card.Render(window.CardSurface, forge.Item, in stage);
        }
        else
        {
            _card.Hide();
        }
    }

    private static bool TryGearHover(
        Vector2 mouse, in ForgeContext forge, ForgeGearList gear, IForgeTab shown, out ItemSlot item, out RectangleF anchor)
    {
        item = ItemSlot.Empty;
        anchor = default;
        return !shown.WholeWidth && gear.TryGetHovered(mouse, forge.Slots, forge.Ox, forge.Oy, out item, out anchor);
    }
}
