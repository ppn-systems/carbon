// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Inventory.Catalog;

/// <summary>The tip of the hovered tab or destroy slot, or the card of the hovered catalog item.</summary>
internal sealed class CatalogPointerCard
{
    private readonly CreativeCatalogPanel _panel;
    private readonly IWorldInventoryView _inventory;

    internal CatalogPointerCard(CreativeCatalogPanel panel, IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _panel = panel;
        _inventory = inventory;
        _card = cards.Card(comparesHeld: false);
    }

    private readonly ItemCardPopup _card;
    private readonly List<UiTextLine> _tipLines = new(2);

    /// <summary>Gets what the card of the catalog item under the pointer says.</summary>
    public ItemCardContent Content => _card.Content;

    public void Hide() => _card.Hide();

    public void Draw(in HudWindowFrame frame, in PlayerModalLayout layout)
    {
        if (frame.Mouse is not { } mouse)
        {
            _card.Hide();
            return;
        }

        if (_panel.Tabs.TryHit(mouse, in layout, out CreativeCatalogCategory tab, out RectangleF anchor))
        {
            this.DrawTip(in frame, GameText.Get(CatalogTabs.CategoryKey(tab)), hint: null, UiPalette.BorderActive, in anchor);
        }
        else if (CatalogDestroySlot.TryHit(mouse, in layout, out anchor))
        {
            this.DrawTip(
                in frame, GameText.Get("creative.destroy_item"), GameText.Get("creative.destroy_item_hint"), CatalogDestroySlot.Edge, in anchor);
        }
        else if (_panel.Grid.TryHit(mouse, in layout, _inventory.Items.Rules.ItemCatalog, out ItemCatalogEntry? entry, out anchor))
        {
            _card.RenderUnowned(in frame, entry!.Id, 1, in anchor);
        }
        else
        {
            _card.Hide();
        }
    }

    private void DrawTip(in HudWindowFrame frame, string title, string? hint, ColorRgba bar, in RectangleF anchor)
    {
        _card.Hide();
        _tipLines.Clear();
        _tipLines.Add(new UiTextLine(title, UiPalette.TextWarm));
        if (!string.IsNullOrWhiteSpace(hint))
        {
            _tipLines.Add(new UiTextLine(hint, UiPalette.TextMuted));
        }

        RectangleF box = UiLineCard.Place(_tipLines, frame.Fonts, in anchor, frame.ViewportWidth, frame.ViewportHeight);
        frame.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: frame.ScreenProj);
        UiLineCard.Draw(frame.SpriteBatch, frame.Skin, in box, bar);
        UiLineCard.DrawText(frame.SpriteBatch, frame.Fonts, _tipLines, in box);
        frame.SpriteBatch.End();
    }
}
