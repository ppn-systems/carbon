// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Abstractions.Configuration;
using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.PlayerTrade;

/// <summary>
/// Draws the player trade window (ADR-059) from the server's last <see cref="PlayerTradeView"/>: my offer and the
/// partner's (3 × 3 grids with the exact items, gold below), lock and confirm badges on each side, the Lock / Confirm /
/// Cancel buttons (Confirm shows the countdown), and the bag to offer from (offered stacks dimmed). Purely visual: the
/// only words are the partner's name, numbers, and the item tooltip (enchant lines included) under the cursor.
/// </summary>
internal sealed class PlayerTradeModalWidget
{
    private static readonly ColorRgba s_goldLight = new(254, 240, 138, 255);
    private static readonly ColorRgba s_badgeOff = new(64, 72, 88, 255);
    private static readonly ColorRgba s_badgeOffLight = new(84, 94, 112, 255);
    private static readonly ColorRgba s_confirm = new(74, 222, 128, 255);
    private static readonly ColorRgba s_confirmLight = new(187, 247, 208, 255);
    private static readonly ColorRgba s_lockOn = new(251, 191, 36, 255);

    private readonly ItemCardPopup _card = new();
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
    /// <param name="pointerDown">Whether the left button is held.</param>
    /// <param name="time">Effect clock in seconds, for forged and enchanted icons.</param>
    /// <param name="quality">Effect quality of those icons.</param>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IVectorArtLibrary? art,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        PlayerTradeView trade,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        DateTimeOffset now,
        float backdropFade = 1f,
        bool pointerDown = false,
        float time = 0f,
        GraphicsQuality quality = GraphicsQuality.High)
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
        UiWindowFrame.DrawScrim(geometryBatch, viewportWidth, viewportHeight, backdropFade);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, world, trade, bag, offered, ox, oy, mouse, now, pointerDown);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        DrawGeometry(geometryBatch, art, world, trade, bag, offered, ox, oy, mouse, now, pointerDown, time, quality);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawText(spriteBatch, skin, fonts, world, trade, bag, offered, ox, oy, mouse, now, pointerDown);
        spriteBatch.End();

        if (hasHover && mouse.HasValue)
        {
            // The same card as the bag (ADR-059), never over the partner's offer: that is what the player is checking.
            _card.Render(
                spriteBatch, geometryBatch, skin, fonts, art, screenProj, world, in hovered,
                HoveredRect(trade, bag, ox, oy, mouse.Value), viewportWidth, viewportHeight, time, quality,
                hoveredIndex, PlayerTradeLayout.OfferCard(ox, oy, mine: false));
        }
        else
        {
            _card.Hide();
        }
    }

    private static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldReadModel world, PlayerTradeView trade, ReadOnlySpan<ItemSlot> bag, ReadOnlySpan<int> offered, float ox, float oy, Vector2? mouse, DateTimeOffset now, bool pointerDown)
    {
        RectangleF close = PlayerTradeLayout.CloseRect(ox, oy);
        UiWindowFrame.Draw(spriteBatch, skin, WindowRect(ox, oy), UiButton.Resolve(in close, mouse, pointerDown));
        UiSurface.DrawCard(spriteBatch, skin, PlayerTradeLayout.OfferCard(ox, oy, mine: true));
        UiSurface.DrawCard(spriteBatch, skin, PlayerTradeLayout.OfferCard(ox, oy, mine: false));
        UiSurface.DrawCard(spriteBatch, skin, PlayerTradeLayout.BagCard(ox, oy));

        for (int i = 0; i < PlayerTradeLayout.OfferColumns * PlayerTradeLayout.OfferColumns; i++)
        {
            RectangleF mine = PlayerTradeLayout.OfferRect(ox, oy, mine: true, i);
            RectangleF theirs = PlayerTradeLayout.OfferRect(ox, oy, mine: false, i);
            bool hasMine = i < trade.MyLines.Count;
            bool hasTheirs = i < trade.TheirLines.Count;
            ItemCell.Draw(spriteBatch, skin, in mine, OfferCell(world, trade.MyLines, i, trade.MyLocked) with { Hover = hasMine && Hover(mouse, mine) });
            ItemCell.Draw(spriteBatch, skin, in theirs, OfferCell(world, trade.TheirLines, i, trade.TheirLocked) with { Hover = hasTheirs && Hover(mouse, theirs) });
        }

        UiSurface.DrawCard(spriteBatch, skin, PlayerTradeLayout.GoldRect(ox, oy, mine: true));
        UiSurface.DrawCard(spriteBatch, skin, PlayerTradeLayout.GoldRect(ox, oy, mine: false));
        for (int i = 0; i < PlayerTradeLayout.GoldChipCount; i++)
        {
            RectangleF chip = PlayerTradeLayout.GoldChipRect(ox, oy, i);
            UiButton.Draw(spriteBatch, skin, in chip, UiButtonKind.Secondary, ChipState(trade, in chip, mouse, pointerDown));
        }

        foreach (PlayerTradeTarget target in (ReadOnlySpan<PlayerTradeTarget>)[PlayerTradeTarget.Lock, PlayerTradeTarget.Confirm, PlayerTradeTarget.Cancel])
        {
            RectangleF button = PlayerTradeLayout.ButtonRect(ox, oy, target);
            UiButton.Draw(spriteBatch, skin, in button, ButtonKind(trade, target), ButtonState(trade, target, in button, mouse, now, pointerDown));
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RectangleF slot = PlayerTradeLayout.BagRect(ox, oy, i);
            bool hover = Hover(mouse, slot) && !bag[i].IsEmpty && !trade.MyLocked;
            ItemCell.Draw(spriteBatch, skin, in slot, BagCell(world, bag[i], offered[i]) with { Hover = hover });
        }
    }

    private static UiButtonKind ButtonKind(PlayerTradeView trade, PlayerTradeTarget target) =>
        target == PlayerTradeTarget.Cancel ? UiButtonKind.Danger
        : target == PlayerTradeTarget.Confirm || trade.MyLocked ? UiButtonKind.Primary
        : UiButtonKind.Secondary;

    // Confirm stays lit once given, so the player sees their own confirmation.
    private static UiButtonState ButtonState(PlayerTradeView trade, PlayerTradeTarget target, in RectangleF button, Vector2? mouse, DateTimeOffset now, bool pointerDown) =>
        UiButton.Resolve(in button, mouse, pointerDown, target != PlayerTradeTarget.Confirm || trade.CanConfirm(now) || trade.MyConfirmed);

    private static UiButtonState ChipState(PlayerTradeView trade, in RectangleF chip, Vector2? mouse, bool pointerDown) =>
        UiButton.Resolve(in chip, mouse, pointerDown, !trade.MyLocked);

    private static RectangleF WindowRect(float ox, float oy) => new(ox, oy, PlayerTradeLayout.PanelW, PlayerTradeLayout.PanelH);

    private static void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, IWorldReadModel world, PlayerTradeView trade, ReadOnlySpan<ItemSlot> bag, ReadOnlySpan<int> offered, float ox, float oy, Vector2? mouse, DateTimeOffset now, bool pointerDown, float time, GraphicsQuality quality)
    {
        PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Trade, PlayerTradeLayout.HeaderIconRect(ox, oy), UiPalette.GoldText, s_goldLight);
        UiWindowFrame.DrawCloseGlyph(batch, WindowRect(ox, oy));

        DrawBadges(batch, ox, oy, mine: true, trade.MyLocked, trade.MyConfirmed);
        DrawBadges(batch, ox, oy, mine: false, trade.TheirLocked, trade.TheirConfirmed);

        for (int i = 0; i < trade.MyLines.Count && i < 9; i++)
        {
            ItemCell.DrawIcon(batch, art, PlayerTradeLayout.OfferRect(ox, oy, mine: true, i), OfferCell(world, trade.MyLines, i, trade.MyLocked), time, quality);
        }

        for (int i = 0; i < trade.TheirLines.Count && i < 9; i++)
        {
            ItemCell.DrawIcon(batch, art, PlayerTradeLayout.OfferRect(ox, oy, mine: false, i), OfferCell(world, trade.TheirLines, i, trade.TheirLocked), time, quality);
        }

        DrawCoin(batch, PlayerTradeLayout.GoldRect(ox, oy, mine: true));
        DrawCoin(batch, PlayerTradeLayout.GoldRect(ox, oy, mine: false));

        RectangleF lockAt = LabelAt(trade, PlayerTradeTarget.Lock, ox, oy, mouse, now, pointerDown);
        PlayerTradeGlyphs.Draw(batch, trade.MyLocked ? PlayerTradeGlyph.Lock : PlayerTradeGlyph.Unlock, Shrink(lockAt), trade.MyLocked ? s_lockOn : UiPalette.TextPrimary, UiPalette.TextOutline);
        bool counting = trade.Phase == PlayerTradePhase.Locked && trade.ConfirmSecondsLeft(now) > 0f;
        if (!counting)
        {
            PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Check, Shrink(LabelAt(trade, PlayerTradeTarget.Confirm, ox, oy, mouse, now, pointerDown)), trade.CanConfirm(now) || trade.MyConfirmed ? UiPalette.TextPrimary : s_badgeOffLight, UiPalette.TextPrimary);
        }
        else
        {
            // The countdown fills the button left to right.
            RectangleF confirm = PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Confirm);
            float share = 1f - Math.Clamp(trade.ConfirmSecondsLeft(now) / 3f, 0f, 1f);
            batch.FillRectangle(new RectangleF(confirm.X + 4f, confirm.Bottom - 7f, (confirm.Width - 8f) * share, 3f), s_confirm);
        }

        PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Cross, Shrink(LabelAt(trade, PlayerTradeTarget.Cancel, ox, oy, mouse, now, pointerDown)), UiPalette.TextPrimary, UiPalette.TextPrimary);

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            ItemCell.DrawIcon(batch, art, PlayerTradeLayout.BagRect(ox, oy, i), BagCell(world, bag[i], offered[i]), time, quality);
        }
    }

    private static ItemCellState OfferCell(IWorldReadModel world, IReadOnlyList<PlayerTradeLineView> lines, int index, bool locked) =>
        index < lines.Count
            ? ItemCellState.Of(world.Items.Rules, lines[index].Item) with { Chosen = locked }
            : new ItemCellState { Empty = true };

    // What stays in the bag; a stack with something on offer is marked set aside, and a fully offered one has no amount.
    private static ItemCellState BagCell(IWorldReadModel world, in ItemSlot slot, int offered) =>
        ItemCellState.Of(world.Items.Rules, in slot) with { Amount = slot.Quantity - offered, SetAside = offered > 0 };

    private static RectangleF LabelAt(PlayerTradeView trade, PlayerTradeTarget target, float ox, float oy, Vector2? mouse, DateTimeOffset now, bool pointerDown)
    {
        RectangleF button = PlayerTradeLayout.ButtonRect(ox, oy, target);
        return UiButton.LabelRect(in button, ButtonState(trade, target, in button, mouse, now, pointerDown));
    }

    private static void DrawBadges(GeometryBatch batch, float ox, float oy, bool mine, bool locked, bool confirmed)
    {
        PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Lock, PlayerTradeLayout.BadgeRect(ox, oy, mine, 1), locked ? s_lockOn : s_badgeOff, locked ? UiPalette.TextOutline : s_badgeOffLight);
        PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Check, PlayerTradeLayout.BadgeRect(ox, oy, mine, 0), confirmed ? s_confirm : s_badgeOff, confirmed ? s_confirmLight : s_badgeOffLight);
    }

    private static void DrawCoin(GeometryBatch batch, RectangleF gold) =>
        PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Coin, new RectangleF(gold.X + 4f, gold.Y + 3f, 20f, 20f), UiPalette.GoldText, s_goldLight);

    private void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldReadModel world, PlayerTradeView trade, ReadOnlySpan<ItemSlot> bag, ReadOnlySpan<int> offered, float ox, float oy, Vector2? mouse, DateTimeOffset now, bool pointerDown)
    {
        BitmapFont font = fonts.Ui;
        ColorRgba black = UiPalette.TextOutline;
        RectangleF header = PlayerTradeLayout.HeaderIconRect(ox, oy);
        UiWindowFrame.DrawTitle(spriteBatch, font, trade.PartnerName, header.Right + 8f, oy, PlayerTradeLayout.PanelW - 110f);

        for (int i = 0; i < trade.MyLines.Count && i < 9; i++)
        {
            ItemCell.DrawText(spriteBatch, skin, fonts, PlayerTradeLayout.OfferRect(ox, oy, mine: true, i), OfferCell(world, trade.MyLines, i, trade.MyLocked));
        }

        for (int i = 0; i < trade.TheirLines.Count && i < 9; i++)
        {
            ItemCell.DrawText(spriteBatch, skin, fonts, PlayerTradeLayout.OfferRect(ox, oy, mine: false, i), OfferCell(world, trade.TheirLines, i, trade.TheirLocked));
        }

        DrawGold(spriteBatch, font, trade.MyGold, PlayerTradeLayout.GoldRect(ox, oy, mine: true), black);
        DrawGold(spriteBatch, font, trade.TheirGold, PlayerTradeLayout.GoldRect(ox, oy, mine: false), black);
        for (int i = 0; i < PlayerTradeLayout.GoldChipCount; i++)
        {
            RectangleF chip = PlayerTradeLayout.GoldChipRect(ox, oy, i);
            string label = _goldChipLabels[i];
            UiButton.DrawLabel(spriteBatch, font, label, in chip, ChipState(trade, in chip, mouse, pointerDown));
        }

        float left = trade.ConfirmSecondsLeft(now);
        if (left > 0f)
        {
            RectangleF confirm = PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Confirm);
            Span<char> secBuf = stackalloc char[16];
            if (((int)MathF.Ceiling(left)).TryFormat(secBuf, out int secLen, provider: CultureInfo.InvariantCulture))
            {
                ReadOnlySpan<char> seconds = secBuf[..secLen];
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, seconds, new RectangleF(confirm.X, confirm.Y - 2f, confirm.Width, confirm.Height), UiPalette.TextPrimary, black, UiMetrics.BodyScale);
            }
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            ItemCell.DrawText(spriteBatch, skin, fonts, PlayerTradeLayout.BagRect(ox, oy, i), BagCell(world, bag[i], offered[i]));
        }
    }

    private static void DrawGold(SpriteBatch spriteBatch, BitmapFont font, long gold, RectangleF row, ColorRgba black)
    {
        Span<char> goldBuf = stackalloc char[32];
        if (gold.TryFormat(goldBuf, out int len, "N0", CultureInfo.InvariantCulture))
        {
            ReadOnlySpan<char> text = goldBuf[..len];
            TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.BodyScale);
            spriteBatch.DrawOutlinedString(font, text, new Vector2(row.Right - size.Width - 8f, MathF.Floor(row.Y + ((row.Height - size.Height) * 0.5f))), UiPalette.GoldText, black, 1, UiMetrics.BodyScale);
        }
    }

    internal static bool TryGetHoveredItem(PlayerTradeView trade, ReadOnlySpan<ItemSlot> bag, float ox, float oy, Vector2? mouse, out ItemSlot item, out int index)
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
                // The partner's bag slot says nothing about mine.
                index = -1;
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

    // The cell TryGetHoveredItem found, for the tooltip's anchor.
    private static RectangleF HoveredRect(PlayerTradeView trade, ReadOnlySpan<ItemSlot> bag, float ox, float oy, Vector2 mouse)
    {
        for (int i = 0; i < 9; i++)
        {
            RectangleF mine = PlayerTradeLayout.OfferRect(ox, oy, mine: true, i);
            if (i < trade.MyLines.Count && mine.Contains(mouse))
            {
                return mine;
            }

            RectangleF theirs = PlayerTradeLayout.OfferRect(ox, oy, mine: false, i);
            if (i < trade.TheirLines.Count && theirs.Contains(mouse))
            {
                return theirs;
            }
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RectangleF slot = PlayerTradeLayout.BagRect(ox, oy, i);
            if (!bag[i].IsEmpty && slot.Contains(mouse))
            {
                return slot;
            }
        }

        return default;
    }

    private static bool Hover(Vector2? mouse, RectangleF rect) => mouse.HasValue && rect.Contains(mouse.Value);

    private static RectangleF Shrink(RectangleF button) => new(button.X + ((button.Width - 28f) * 0.5f), button.Y + 4f, 28f, 28f);
}
