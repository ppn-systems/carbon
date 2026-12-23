// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>The item card of a letter's stack under the cursor, so the recipient sees its enchantments and gems.</summary>
internal sealed class MailTooltip
{
    private readonly ItemTooltipBuilder _tooltip = new();

    /// <summary>Draws the card of the hovered stack.</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        GameFontSet fonts,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        MailContents contents,
        MailViewState view,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse)
    {
        if (mouse is not Vector2 at || view.Tab != MailTab.Inbox || MailLabels.Opened(contents, view) is not { } opened)
        {
            return;
        }

        (float ox, float oy) = MailLayout.Origin(viewportWidth, viewportHeight);
        for (int i = 0; i < opened.Items.Count; i++)
        {
            RectangleF rect = MailLayout.DetailSlot(ox, oy, i);
            if (!rect.Contains(at))
            {
                continue;
            }

            ItemSlot item = opened.Items[i];
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            world.CopyInventorySlots(bag);
            _ = _tooltip.Update(world.Items, i, in item, ushort.MaxValue, world.Foods, bag);
            if (_tooltip.Lines.Count == 0)
            {
                return;
            }

            RectangleF tip = TooltipRenderer.Place(_tooltip.Lines, fonts, rect, MailLayout.Window(ox, oy), viewportWidth, viewportHeight);
            ItemRarity rarity = ItemRarityColors.GetRarity(world.Items.Rules, item.ItemId);
            geometryBatch.Begin(screenProj);
            TooltipRenderer.DrawPanel(geometryBatch, in tip, rarity == ItemRarity.Common ? UiPalette.BorderOuter : ItemRarityColors.GetBorder(rarity));
            geometryBatch.End();
            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
            TooltipRenderer.DrawLines(spriteBatch, fonts, _tooltip.Lines, in tip);
            spriteBatch.End();
            return;
        }
    }
}
