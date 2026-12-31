// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using static Carbon.Desktop.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>Draws the forge window around its shown tab: the frame, the tabs, the gear grid and the card under the pointer.</summary>
internal sealed class ForgeWindowPainter
{
    internal ForgeWindowPainter(ItemCardFactory cards) => _card = cards.Card();

    private static readonly string[] s_tabKeys = ["enchanting.tab.enhance", "enchanting.tab.enchant", "forge.socket.tab"];

    private readonly UiTabStrip _strip = new();
    private readonly ItemCardPopup _card;
    private readonly UiGlyphQueue _signs = new();

    public void DrawSkin(in ForgeFrame frame, ForgeTab shownTab, ForgeGearList gear, IForgeTab shown)
    {
        ForgeContext forge = frame.Forge;
        RectangleF window = GetWindowRect(forge.Ox, forge.Oy);
        RectangleF close = GetCloseButtonRect(forge.Ox, forge.Oy);
        UiWindowFrame.Draw(frame.Window.SpriteBatch, frame.Window.Skin, in window, UiButton.Resolve(in close, frame.Window.Mouse, frame.PointerDown));
        _strip.Draw(
            frame.Window.SpriteBatch, frame.Window.Skin, GetTabsRect(forge.Ox, forge.Oy), TabCount, (int)shownTab, frame.Window.AnimTime, frame.Window.ReduceMotion);
        gear.DrawSkin(in frame);
        UiSurface.DrawCard(frame.Window.SpriteBatch, frame.Window.Skin, GetDetailCardRect(forge.Ox, forge.Oy));
        shown.DrawSkin(in frame);
    }

    public static void DrawGeometry(in ForgeFrame frame, ForgeGearList gear, IForgeTab shown)
    {
        UiWindowFrame.DrawCloseGlyph(frame.Window.Geometry, GetWindowRect(frame.Forge.Ox, frame.Forge.Oy));
        gear.DrawGeometry(in frame);
        shown.DrawGeometry(in frame);
    }

    public void DrawText(in ForgeFrame frame, ForgeTab shownTab, ForgeGearList gear, IForgeTab shown)
    {
        ForgeContext forge = frame.Forge;
        gear.DrawCellText(in frame);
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

        gear.DrawText(in frame);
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
        HudWindowFrame window = frame.Window;
        RectangleF stage = GetStageRect(forge.Ox, forge.Oy);
        if (gear.TryGetHovered(mouse, forge.Slots, forge.Ox, forge.Oy, out ItemSlot item, out RectangleF anchor) ||
            shown.TryHover(mouse, in forge, out item, out anchor))
        {
            _card.Render(window.CardSurface, in item, in anchor);
        }
        else if (forge.Slot >= 0 && stage.Contains(mouse))
        {
            _card.Render(window.CardSurface, forge.Item, in stage);
        }
        else
        {
            _card.Hide();
        }
    }
}
