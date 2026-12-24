// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// Screen rectangles of the compact Minecraft-style inventory modal: 4 vertical armor slots on the far left beside
/// a compact character preview, 2 accessory/ring slots aligned flush to the top beside the character, a concise stats
/// &amp; wallet summary card with a Details &amp; Points popup button on the right, and the 3x9 bag + 1x9 hotbar below.
/// </summary>
internal static class InventoryModalLayout
{
    internal const float BaseSlotSize = 56f;
    internal const float BaseSlotGap = 5f;
    internal const float BaseStageHeight = 192f;
    internal const float BaseEquipSlotSize = 42f;

    /// <summary>Item icon size in a backpack/hotbar slot: icons cover at least 65% of the slot edge.</summary>
    internal const float BaseBagIconSize = 44f;

    /// <summary>Item icon size in an equipment slot.</summary>
    internal const float BaseEquipIconSize = 33f;
    internal const float BaseEquipGap = 4f;
    internal const float BaseDollWidth = 104f;

    internal static RectangleF GetStageCardRect(in PlayerModalLayout layout) =>
        new(layout.ContentX, layout.ContentY, layout.ContentW, MathF.Round(BaseStageHeight * layout.Scale));

    internal static RectangleF GetPaperDollRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF stage = GetStageCardRect(in layout);
        float equipSize = MathF.Round(BaseEquipSlotSize * s);
        float equipGap = MathF.Round(BaseEquipGap * s);
        float equipHeight = (4f * equipSize) + (3f * equipGap);
        float topY = stage.Y + MathF.Floor((stage.Height - equipHeight) * 0.5f);
        float armorX = stage.X + MathF.Round(8f * s);
        float dollX = armorX + equipSize + MathF.Round(6f * s);
        float dollW = MathF.Round(BaseDollWidth * s);
        return new RectangleF(dollX, topY, dollW, equipHeight);
    }

    internal static RectangleF GetSlotRect(in PlayerModalLayout layout, int slotIndex)
    {
        float s = layout.Scale;
        float slotSize = MathF.Round(BaseSlotSize * s);
        float slotGap = MathF.Round(BaseSlotGap * s);

        if (slotIndex >= PlayerInventoryLayout.BagLimit)
        {
            RectangleF stage = GetStageCardRect(in layout);
            RectangleF doll = GetPaperDollRect(in layout);
            float equipSize = MathF.Round(BaseEquipSlotSize * s);
            float equipGap = MathF.Round(BaseEquipGap * s);
            float armorX = stage.X + MathF.Round(8f * s);
            float ringX = doll.Right + MathF.Round(6f * s);
            int equipIdx = slotIndex - PlayerInventoryLayout.BagLimit;
            if (equipIdx < 4)
            {
                return new RectangleF(armorX, doll.Y + (equipIdx * (equipSize + equipGap)), equipSize, equipSize);
            }

            int ringIdx = equipIdx - 4;
            return new RectangleF(ringX, doll.Y + (ringIdx * (equipSize + equipGap)), equipSize, equipSize);
        }

        float bagStartY = layout.ContentY + MathF.Round(BaseStageHeight * s) + MathF.Round(10f * s);
        if (slotIndex < 9)
        {
            float hotbarY = bagStartY + (3f * slotSize) + (2f * slotGap) + MathF.Round(14f * s);
            return new RectangleF(layout.ContentX + (slotIndex * (slotSize + slotGap)), hotbarY, slotSize, slotSize);
        }

        int bagIdx = slotIndex - 9;
        int col = bagIdx % 9;
        int row = bagIdx / 9;
        return new RectangleF(
            layout.ContentX + (col * (slotSize + slotGap)),
            bagStartY + (row * (slotSize + slotGap)),
            slotSize,
            slotSize);
    }

    internal static RectangleF GetSummaryCardRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF stage = GetStageCardRect(in layout);
        RectangleF ring1 = GetSlotRect(in layout, PlayerInventoryLayout.Accessory1Slot);
        RectangleF doll = GetPaperDollRect(in layout);
        float left = ring1.Right + MathF.Round(10f * s);
        float right = stage.Right - MathF.Round(8f * s);
        return new RectangleF(left, doll.Y, MathF.Max(120f, right - left), doll.Height);
    }

    /// <summary>Gets the sort button, in the header just left of the close button.</summary>
    internal static RectangleF GetSortButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF close = UiWindowFrame.CloseRect(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), s);
        float width = MathF.Round(92f * s);
        return new RectangleF(close.X - MathF.Round(8f * s) - width, close.Y, width, close.Height);
    }

    /// <summary>Gets the quick stack button, left of the sort button.</summary>
    internal static RectangleF GetQuickStackButtonRect(in PlayerModalLayout layout)
    {
        RectangleF sort = GetSortButtonRect(in layout);
        float width = MathF.Round(132f * layout.Scale);
        return new RectangleF(sort.X - MathF.Round(8f * layout.Scale) - width, sort.Y, width, sort.Height);
    }

    internal static RectangleF GetCharacterDetailsButtonRect(in PlayerModalLayout layout) =>
        GetBottomButtonRect(in layout, rightHalf: false);

    internal static RectangleF GetSkillsButtonRect(in PlayerModalLayout layout) =>
        GetBottomButtonRect(in layout, rightHalf: true);

    private static RectangleF GetBottomButtonRect(in PlayerModalLayout layout, bool rightHalf)
    {
        float s = layout.Scale;
        RectangleF card = GetSummaryCardRect(in layout);
        float pad = MathF.Round(10f * s);
        float gap = MathF.Round(6f * s);
        float h = MathF.Round(34f * s);
        float totalW = card.Width - (pad * 2f);
        float halfW = MathF.Floor((totalW - gap) * 0.5f);
        float x = rightHalf ? card.X + pad + halfW + gap : card.X + pad;
        float w = rightHalf ? totalW - halfW - gap : halfW;
        return new RectangleF(x, card.Bottom - pad - h, w, h);
    }

    /// <summary>Gets the wallet coin and diamond icon centres and the icon size inside the summary card.</summary>
    internal static (Vector2 CoinCenter, Vector2 DiamondCenter, float IconSize) GetWalletGeometry(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF card = GetSummaryCardRect(in layout);
        float pad = MathF.Round(10f * s);
        float iconSize = MathF.Round(16f * s);
        float y = card.Y + MathF.Round(42f * s);
        float coinX = card.X + pad;
        float diamondX = card.X + MathF.Round(card.Width * 0.52f);
        return (new Vector2(coinX + (iconSize * 0.5f), y), new Vector2(diamondX + (iconSize * 0.5f), y), iconSize);
    }
}
