// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Rendering.Fonts;
using Carbon.Desktop.Rendering.Hud.Inventory;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Rendering.Hud.PlayerTrade;

/// <summary>
/// Draws the player trade window (ADR-059) from the server's last <see cref="PlayerTradeView"/>: my offer and the
/// partner's (3 × 3 grids with the exact items, gold below), lock and confirm badges on each side, the Lock / Confirm /
/// Cancel buttons (Confirm shows the countdown), and the bag to offer from (offered stacks dimmed). Purely visual: the
/// only words are the partner's name, numbers, and the item tooltip (enchant lines included) under the cursor.
/// </summary>
internal sealed class PlayerTradeModalWidget
{
    private static readonly ColorRgba s_gold = new(250, 204, 21, 255);
    private static readonly ColorRgba s_goldLight = new(254, 240, 138, 255);
    private static readonly ColorRgba s_badgeOff = new(64, 72, 88, 255);
    private static readonly ColorRgba s_badgeOffLight = new(84, 94, 112, 255);
    private static readonly ColorRgba s_confirm = new(74, 222, 128, 255);
    private static readonly ColorRgba s_confirmLight = new(187, 247, 208, 255);
    private static readonly ColorRgba s_lockOn = new(251, 191, 36, 255);
    private static readonly ColorRgba s_offeredVeil = new(6, 8, 14, 150);

    private readonly ItemTooltipBuilder _tooltip = new();
    private readonly string[] _goldChipLabels = ["1", "10", "100", "1k", "0"];

    /// <summary>Draws the window.</summary>
    /// <param name="spriteBatch">Sprite batch.</param>
    /// <param name="geometryBatch">Geometry batch.</param>
    /// <param name="skin">UI skin.</param>
    /// <param name="fonts">HUD fonts.</param>
    /// <param name="art">Vector art (item icons), when loaded.</param>
    /// <param name="screenProj">Screen projection.</param>
    /// <param name="world">The local bag, wallet and the synced item tables.</param>
    /// <param name="trade">The open trade.</param>
    /// <param name="viewportWidth">Viewport width.</param>
    /// <param name="viewportHeight">Viewport height.</param>
    /// <param name="mouse">Cursor position, when known.</param>
    /// <param name="now">Client time (the confirm countdown).</param>
    /// <param name="backdropFade">Open/close fade of the scrim.</param>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IVectorArtStore? art,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        PlayerTradeView trade,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        DateTimeOffset now,
        float backdropFade = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(trade);
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(bag);
        Span<int> offered = stackalloc int[PlayerInventoryLayout.BagLimit];
        for (int i = 0; i < trade.MyLines.Count; i++)
        {
            if (trade.MyLines[i].BagSlot < offered.Length)
            {
                offered[trade.MyLines[i].BagSlot] = trade.MyLines[i].Item.Quantity;
            }
        }

        (float ox, float oy) = PlayerTradeLayout.Origin(viewportWidth, viewportHeight);
        bool hasHover = TryGetHoveredItem(trade, bag, ox, oy, mouse, out ItemSlot hovered, out int hoveredIndex);

        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, viewportHeight), new ColorRgba(4, 6, 12, ModalTransition.ScaleAlpha(138, backdropFade)));
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, trade, bag, ox, oy, mouse, now);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        DrawGeometry(geometryBatch, art, trade, bag, offered, ox, oy, now);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawText(spriteBatch, fonts.Ui, trade, bag, offered, ox, oy, now);
        if (hasHover && mouse.HasValue)
        {
            _ = _tooltip.Update(world.Items, hoveredIndex, in hovered, world.LocalPlayerLevel, world.Foods);
            this.DrawTooltip(spriteBatch, skin, fonts, mouse.Value, viewportWidth, viewportHeight);
        }

        spriteBatch.End();
    }

    private static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, PlayerTradeView trade, ReadOnlySpan<ItemSlot> bag, float ox, float oy, Vector2? mouse, DateTimeOffset now)
    {
        bool bothLocked = trade.Phase == PlayerTradePhase.Locked;
        skin.DrawWindow(spriteBatch, new RectangleF(ox, oy, PlayerTradeLayout.PanelW, PlayerTradeLayout.PanelH), bothLocked ? UiPalette.BorderActive : UiPalette.BorderOuter, bodyAlpha: 246);
        skin.DrawCard(spriteBatch, PlayerTradeLayout.OfferCard(ox, oy, mine: true), trade.MyLocked ? UiPalette.BorderActive : UiPalette.BorderSubtle, bodyAlpha: 236);
        skin.DrawCard(spriteBatch, PlayerTradeLayout.OfferCard(ox, oy, mine: false), trade.TheirLocked ? UiPalette.BorderActive : UiPalette.BorderSubtle, bodyAlpha: 236);
        skin.DrawCard(spriteBatch, PlayerTradeLayout.BagCard(ox, oy), UiPalette.BorderSubtle, bodyAlpha: 236);

        RectangleF close = PlayerTradeLayout.CloseRect(ox, oy);
        skin.DrawButton(spriteBatch, in close, Hover(mouse, close) ? new ColorRgba(158, 46, 52, 245) : UiPalette.DangerFill, UiPalette.DangerBorder);

        for (int i = 0; i < PlayerTradeLayout.OfferColumns * PlayerTradeLayout.OfferColumns; i++)
        {
            RectangleF mine = PlayerTradeLayout.OfferRect(ox, oy, mine: true, i);
            RectangleF theirs = PlayerTradeLayout.OfferRect(ox, oy, mine: false, i);
            skin.DrawSlot(spriteBatch, in mine, Hover(mouse, mine) && i < trade.MyLines.Count ? UiPalette.SlotHoverFill : UiPalette.SlotFill, trade.MyLocked ? UiPalette.BorderActive : UiPalette.BorderSubtle);
            skin.DrawSlot(spriteBatch, in theirs, UiPalette.SlotFill, trade.TheirLocked ? UiPalette.BorderActive : UiPalette.BorderSubtle);
        }

        skin.DrawInset(spriteBatch, PlayerTradeLayout.GoldRect(ox, oy, mine: true), UiPalette.SlotFill, UiPalette.BorderSubtle);
        skin.DrawInset(spriteBatch, PlayerTradeLayout.GoldRect(ox, oy, mine: false), UiPalette.SlotFill, UiPalette.BorderSubtle);
        for (int i = 0; i < PlayerTradeLayout.GoldChipCount; i++)
        {
            RectangleF chip = PlayerTradeLayout.GoldChipRect(ox, oy, i);
            skin.DrawButton(spriteBatch, in chip, trade.MyLocked ? UiPalette.SlotFill : Hover(mouse, chip) ? UiPalette.SlotHoverFill : UiPalette.CardFill, UiPalette.BorderSubtle);
        }

        RectangleF lockButton = PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Lock);
        skin.DrawButton(spriteBatch, in lockButton, trade.MyLocked ? new ColorRgba(120, 86, 20, 245) : Hover(mouse, lockButton) ? UiPalette.SlotHoverFill : UiPalette.CardFill, trade.MyLocked ? UiPalette.BorderActive : UiPalette.BorderOuter);

        RectangleF confirm = PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Confirm);
        bool canConfirm = trade.CanConfirm(now);
        skin.DrawButton(
            spriteBatch,
            in confirm,
            trade.MyConfirmed ? UiPalette.ConfirmHoverFill : canConfirm ? (Hover(mouse, confirm) ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill) : UiPalette.SlotFill,
            canConfirm || trade.MyConfirmed ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);

        RectangleF cancel = PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Cancel);
        skin.DrawButton(spriteBatch, in cancel, Hover(mouse, cancel) ? new ColorRgba(158, 46, 52, 245) : UiPalette.DangerFill, UiPalette.DangerBorder);

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RectangleF slot = PlayerTradeLayout.BagRect(ox, oy, i);
            bool hover = Hover(mouse, slot) && !bag[i].IsEmpty && !trade.MyLocked;
            skin.DrawSlot(spriteBatch, in slot, hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill, UiPalette.BorderSubtle);
        }
    }

    private static void DrawGeometry(GeometryBatch batch, IVectorArtStore? art, PlayerTradeView trade, ReadOnlySpan<ItemSlot> bag, ReadOnlySpan<int> offered, float ox, float oy, DateTimeOffset now)
    {
        TradeGlyphs.Draw(batch, TradeGlyph.Trade, PlayerTradeLayout.HeaderIconRect(ox, oy), s_gold, s_goldLight);
        TradeGlyphs.Draw(batch, TradeGlyph.Cross, PlayerTradeLayout.CloseRect(ox, oy), UiPalette.TextPrimary, UiPalette.TextPrimary);

        DrawBadges(batch, ox, oy, mine: true, trade.MyLocked, trade.MyConfirmed);
        DrawBadges(batch, ox, oy, mine: false, trade.TheirLocked, trade.TheirConfirmed);

        for (int i = 0; i < trade.MyLines.Count && i < 9; i++)
        {
            DrawItem(batch, art, PlayerTradeLayout.OfferRect(ox, oy, mine: true, i), trade.MyLines[i].Item, 38f);
        }

        for (int i = 0; i < trade.TheirLines.Count && i < 9; i++)
        {
            DrawItem(batch, art, PlayerTradeLayout.OfferRect(ox, oy, mine: false, i), trade.TheirLines[i].Item, 38f);
        }

        DrawCoin(batch, PlayerTradeLayout.GoldRect(ox, oy, mine: true));
        DrawCoin(batch, PlayerTradeLayout.GoldRect(ox, oy, mine: false));

        TradeGlyphs.Draw(batch, trade.MyLocked ? TradeGlyph.Lock : TradeGlyph.Unlock, Shrink(PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Lock)), trade.MyLocked ? s_lockOn : UiPalette.TextPrimary, UiPalette.TextOutline);
        bool counting = trade.Phase == PlayerTradePhase.Locked && trade.ConfirmSecondsLeft(now) > 0f;
        if (!counting)
        {
            TradeGlyphs.Draw(batch, TradeGlyph.Check, Shrink(PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Confirm)), trade.CanConfirm(now) || trade.MyConfirmed ? UiPalette.TextPrimary : s_badgeOffLight, UiPalette.TextPrimary);
        }
        else
        {
            // The countdown fills the button left to right.
            RectangleF confirm = PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Confirm);
            float share = 1f - Math.Clamp(trade.ConfirmSecondsLeft(now) / 3f, 0f, 1f);
            batch.FillRectangle(new RectangleF(confirm.X + 4f, confirm.Bottom - 7f, (confirm.Width - 8f) * share, 3f), s_confirm);
        }

        TradeGlyphs.Draw(batch, TradeGlyph.Cross, Shrink(PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Cancel)), UiPalette.TextPrimary, UiPalette.TextPrimary);

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (bag[i].IsEmpty)
            {
                continue;
            }

            RectangleF slot = PlayerTradeLayout.BagRect(ox, oy, i);
            DrawItem(batch, art, slot, bag[i], 28f, backdrop: true);
            if (offered[i] > 0)
            {
                batch.FillRectangle(slot, s_offeredVeil);
                TradeGlyphs.Draw(batch, TradeGlyph.Trade, new RectangleF(slot.X + 1f, slot.Y + 1f, 14f, 14f), s_gold, s_goldLight);
            }
        }
    }

    private static void DrawBadges(GeometryBatch batch, float ox, float oy, bool mine, bool locked, bool confirmed)
    {
        TradeGlyphs.Draw(batch, TradeGlyph.Lock, PlayerTradeLayout.BadgeRect(ox, oy, mine, 1), locked ? s_lockOn : s_badgeOff, locked ? UiPalette.TextOutline : s_badgeOffLight);
        TradeGlyphs.Draw(batch, TradeGlyph.Check, PlayerTradeLayout.BadgeRect(ox, oy, mine, 0), confirmed ? s_confirm : s_badgeOff, confirmed ? s_confirmLight : s_badgeOffLight);
    }

    private static void DrawCoin(GeometryBatch batch, RectangleF gold) =>
        TradeGlyphs.Draw(batch, TradeGlyph.Coin, new RectangleF(gold.X + 4f, gold.Y + 3f, 20f, 20f), s_gold, s_goldLight);

    private static void DrawItem(GeometryBatch batch, IVectorArtStore? art, RectangleF slot, in ItemSlot item, float size, bool backdrop = false)
    {
        if (item.IsEmpty || art is null || !art.TryGetItem(item.ItemId, out CompiledItemVectorArt? icon))
        {
            return;
        }

        Vector2 center = new(slot.X + (slot.Width * 0.5f), slot.Y + (slot.Height * 0.5f));
        if (backdrop)
        {
            ItemTierBackdrop.Draw(batch, icon, center, slot.Width);
        }

        VectorRigRenderer.DrawItemIcon(batch, icon, center, size);
    }

    private void DrawText(SpriteBatch spriteBatch, BitmapFont font, PlayerTradeView trade, ReadOnlySpan<ItemSlot> bag, ReadOnlySpan<int> offered, float ox, float oy, DateTimeOffset now)
    {
        ColorRgba black = UiPalette.TextOutline;
        RectangleF header = PlayerTradeLayout.HeaderIconRect(ox, oy);
        spriteBatch.DrawOutlinedString(font, trade.PartnerName, new Vector2(header.Right + 8f, header.Y + 4f), UiPalette.TextWarm, black, 1, 1f);

        for (int i = 0; i < trade.MyLines.Count && i < 9; i++)
        {
            DrawCorner(spriteBatch, font, trade.MyLines[i].Item, PlayerTradeLayout.OfferRect(ox, oy, mine: true, i), black);
        }

        for (int i = 0; i < trade.TheirLines.Count && i < 9; i++)
        {
            DrawCorner(spriteBatch, font, trade.TheirLines[i].Item, PlayerTradeLayout.OfferRect(ox, oy, mine: false, i), black);
        }

        DrawGold(spriteBatch, font, trade.MyGold, PlayerTradeLayout.GoldRect(ox, oy, mine: true), black);
        DrawGold(spriteBatch, font, trade.TheirGold, PlayerTradeLayout.GoldRect(ox, oy, mine: false), black);
        for (int i = 0; i < PlayerTradeLayout.GoldChipCount; i++)
        {
            RectangleF chip = PlayerTradeLayout.GoldChipRect(ox, oy, i);
            string label = _goldChipLabels[i];
            TextMeasureOutcome size = font.MeasureString(label, TextLayoutOptions.Default);
            spriteBatch.DrawOutlinedString(font, label, new Vector2(MathF.Floor(chip.X + ((chip.Width - size.Width) * 0.5f)), MathF.Floor(chip.Y + ((chip.Height - size.Height) * 0.5f))), trade.MyLocked ? UiPalette.TextMuted : s_goldLight, black, 1, 1f);
        }

        float left = trade.ConfirmSecondsLeft(now);
        if (left > 0f)
        {
            RectangleF confirm = PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Confirm);
            string seconds = ((int)MathF.Ceiling(left)).ToString(CultureInfo.InvariantCulture);
            TextMeasureOutcome size = font.MeasureString(seconds, TextLayoutOptions.Default);
            spriteBatch.DrawOutlinedString(font, seconds, new Vector2(MathF.Floor(confirm.X + ((confirm.Width - size.Width) * 0.5f)), MathF.Floor(confirm.Y + ((confirm.Height - size.Height) * 0.5f)) - 2f), UiPalette.TextPrimary, black, 1, 1f);
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            // What stays in the bag; a fully offered stack shows only its trade mark.
            int shown = bag[i].Quantity - offered[i];
            if (!bag[i].IsEmpty && shown > 0 && (bag[i].Quantity > 1 || offered[i] > 0))
            {
                DrawCount(spriteBatch, font, shown, PlayerTradeLayout.BagRect(ox, oy, i), black);
            }
        }
    }

    private static void DrawCorner(SpriteBatch spriteBatch, BitmapFont font, in ItemSlot item, RectangleF slot, ColorRgba black)
    {
        if (item.Quantity > 1)
        {
            DrawCount(spriteBatch, font, item.Quantity, slot, black);
        }

        if (item.UpgradeLevel > 0)
        {
            string level = "+" + item.UpgradeLevel.ToString(CultureInfo.InvariantCulture);
            spriteBatch.DrawOutlinedString(font, level, new Vector2(slot.X + 3f, slot.Y + 1f), s_goldLight, black, 1, 1f);
        }
    }

    private static void DrawGold(SpriteBatch spriteBatch, BitmapFont font, long gold, RectangleF row, ColorRgba black)
    {
        string text = gold.ToString("N0", CultureInfo.InvariantCulture);
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default);
        spriteBatch.DrawOutlinedString(font, text, new Vector2(row.Right - size.Width - 8f, MathF.Floor(row.Y + ((row.Height - size.Height) * 0.5f))), s_goldLight, black, 1, 1f);
    }

    private static void DrawCount(SpriteBatch spriteBatch, BitmapFont font, int count, RectangleF slot, ColorRgba black)
    {
        string text = count.ToString(CultureInfo.InvariantCulture);
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default);
        spriteBatch.DrawOutlinedString(font, text, new Vector2(slot.Right - size.Width - 3f, slot.Bottom - size.Height - 1f), UiPalette.TextPrimary, black, 1, 1f);
    }

    private void DrawTooltip(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        IReadOnlyList<ItemTooltipLine> lines = _tooltip.Lines;
        if (lines.Count == 0)
        {
            return;
        }

        const float PadX = 10f;
        const float LineH = 22f;
        float maxW = 0f;
        for (int i = 0; i < lines.Count; i++)
        {
            maxW = MathF.Max(maxW, fonts.Resolve(lines[i].FontRole).MeasureString(lines[i].Text, TextLayoutOptions.Default).Width);
        }

        float w = Math.Clamp(MathF.Ceiling(maxW) + (PadX * 2f), 200f, MathF.Max(200f, viewportWidth - 16f));
        float h = (lines.Count * LineH) + 14f;
        float x = Math.Clamp(mouse.X + 16f, 8f, MathF.Max(8f, viewportWidth - w - 8f));
        float y = Math.Clamp(mouse.Y - h - 8f, 8f, MathF.Max(8f, viewportHeight - h - 8f));
        skin.DrawCard(spriteBatch, new RectangleF(x, y, w, h), UiPalette.BorderOuter, bodyAlpha: 250);
        for (int i = 0; i < lines.Count; i++)
        {
            spriteBatch.DrawOutlinedString(fonts.Resolve(lines[i].FontRole), lines[i].Text, new Vector2(x + PadX, y + 7f + (i * LineH)), lines[i].Color, UiPalette.TextOutline, 1, 1f);
        }
    }

    private static bool TryGetHoveredItem(PlayerTradeView trade, ReadOnlySpan<ItemSlot> bag, float ox, float oy, Vector2? mouse, out ItemSlot item, out int index)
    {
        item = default;
        index = -1;
        if (!mouse.HasValue)
        {
            return false;
        }

        Vector2 m = mouse.Value;
        for (int i = 0; i < 9; i++)
        {
            if (i < trade.MyLines.Count && PlayerTradeLayout.OfferRect(ox, oy, mine: true, i).Contains(m))
            {
                item = trade.MyLines[i].Item;
                index = trade.MyLines[i].BagSlot;
                return true;
            }

            if (i < trade.TheirLines.Count && PlayerTradeLayout.OfferRect(ox, oy, mine: false, i).Contains(m))
            {
                item = trade.TheirLines[i].Item;
                index = trade.TheirLines[i].BagSlot;
                return true;
            }
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!bag[i].IsEmpty && PlayerTradeLayout.BagRect(ox, oy, i).Contains(m))
            {
                item = bag[i];
                index = i;
                return true;
            }
        }

        return false;
    }

    private static bool Hover(Vector2? mouse, RectangleF rect) => mouse.HasValue && rect.Contains(mouse.Value);

    private static RectangleF Shrink(RectangleF button) => new(button.X + ((button.Width - 28f) * 0.5f), button.Y + 4f, 28f, 28f);
}
