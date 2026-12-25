// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Abstractions.Configuration;
using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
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

namespace Carbon.Desktop.Hud.Auction;

/// <summary>Draws the auction window (ADR-086): frames, icons, then words.</summary>
public static class AuctionModalWidget
{
    private static readonly string[] s_tabKeys = ["auction.tab.search", "auction.tab.mine", "auction.tab.claims"];

    /// <summary>Draws the window.</summary>
    public static void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IVectorArtLibrary? art,
        Matrix4x4 screenProj,
        IWorldInventoryView inventory,
        AuctionContents contents,
        AuctionViewState view,
        long gold,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        bool pointerDown,
        float time = 0f,
        GraphicsQuality quality = GraphicsQuality.High)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(fonts);
        BitmapFont font = fonts.Ui;
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentNullException.ThrowIfNull(view);

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        (float ox, float oy) = AuctionLayout.Origin(viewportWidth, viewportHeight);
        uint chosen = (uint)view.SellSlot < PlayerInventoryLayout.BagLimit ? bag[view.SellSlot].ItemId : 0u;
        view.Labels.Refresh(contents, view, inventory, chosen, font);
        view.Labels.RefreshWallet(gold);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, inventory, contents, view, bag, gold, ox, oy, mouse, pointerDown);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        DrawGeometry(geometryBatch, font, art, inventory, contents, view, bag, gold, ox, oy, time, quality);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawText(spriteBatch, skin, fonts, inventory, contents, view, bag, ox, oy);
        spriteBatch.End();
    }

    private static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView inventory,
        AuctionContents contents,
        AuctionViewState view,
        ReadOnlySpan<ItemSlot> bag,
        long gold,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown)
    {
        RectangleF close = AuctionLayout.CloseRect(ox, oy);
        UiWindowFrame.Draw(spriteBatch, skin, AuctionLayout.Window(ox, oy), UiButton.Resolve(in close, mouse, pointerDown));
        for (int i = 0; i < s_tabKeys.Length; i++)
        {
            Button(spriteBatch, skin, AuctionLayout.TabRect(ox, oy, i), mouse, pointerDown, (int)view.Tab == i ? UiButtonKind.Primary : UiButtonKind.Secondary);
        }

        switch (view.Tab)
        {
            case AuctionTab.Search:
                view.Name.DrawSkin(spriteBatch, skin, AuctionLayout.NameRect(ox, oy), Hovered(AuctionLayout.NameRect(ox, oy), mouse));
                Button(spriteBatch, skin, AuctionLayout.CategoryRect(ox, oy), mouse, pointerDown, view.Category != AuctionLimits.Any ? UiButtonKind.Primary : UiButtonKind.Secondary);
                Button(spriteBatch, skin, AuctionLayout.TierRect(ox, oy), mouse, pointerDown, view.Tier != AuctionLimits.Any ? UiButtonKind.Primary : UiButtonKind.Secondary);
                Button(spriteBatch, skin, AuctionLayout.SortRect(ox, oy), mouse, pointerDown, UiButtonKind.Secondary);
                Button(spriteBatch, skin, AuctionLayout.PreviousRect(ox, oy), mouse, pointerDown, UiButtonKind.Secondary);
                Button(spriteBatch, skin, AuctionLayout.NextRect(ox, oy), mouse, pointerDown, UiButtonKind.Secondary);
                for (int i = 0; i < contents.Found.Count && i < AuctionLimits.PageSize; i++)
                {
                    UiSurface.DrawCard(spriteBatch, skin, AuctionLayout.FoundRow(ox, oy, i));
                    if (!contents.Found[i].Own)
                    {
                        UiButtonKind kind = contents.Found[i].Gold > gold ? UiButtonKind.Secondary : UiButtonKind.Primary;
                        Button(spriteBatch, skin, AuctionLayout.BuyRect(ox, oy, i), mouse, pointerDown, kind);
                    }
                }

                break;
            case AuctionTab.Mine:
                for (int i = 0; i < contents.Mine.Count && i < AuctionLayout.MineRows; i++)
                {
                    UiSurface.DrawCard(spriteBatch, skin, AuctionLayout.MineRow(ox, oy, i));
                    Button(spriteBatch, skin, AuctionLayout.CancelRect(ox, oy, i), mouse, pointerDown, UiButtonKind.Danger);
                }

                for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
                {
                    RectangleF rect = AuctionLayout.BagRect(ox, oy, i);
                    ItemCell.Draw(spriteBatch, skin, in rect, Cell(inventory, bag[i]) with { Chosen = i == view.SellSlot, Hover = Hovered(rect, mouse) && !bag[i].IsEmpty });
                }

                view.Price.DrawSkin(spriteBatch, skin, AuctionLayout.PriceRect(ox, oy), Hovered(AuctionLayout.PriceRect(ox, oy), mouse));
                Button(spriteBatch, skin, AuctionLayout.SellRect(ox, oy), mouse, pointerDown, UiButtonKind.Primary);
                break;
            case AuctionTab.Claims:
            default:
                for (int i = 0; i < contents.Claims.Count && i < AuctionLimits.MaxClaimsShown; i++)
                {
                    UiSurface.DrawCard(spriteBatch, skin, AuctionLayout.ClaimRect(ox, oy, i));
                    Button(spriteBatch, skin, AuctionLayout.ClaimButton(ox, oy, i), mouse, pointerDown, UiButtonKind.Primary);
                }

                break;
        }
    }

    private static void DrawGeometry(
        GeometryBatch batch,
        BitmapFont font,
        IVectorArtLibrary? art,
        IWorldInventoryView inventory,
        AuctionContents contents,
        AuctionViewState view,
        ReadOnlySpan<ItemSlot> bag,
        long gold,
        float ox,
        float oy,
        float time,
        GraphicsQuality quality)
    {
        UiWindowFrame.DrawCloseGlyph(batch, AuctionLayout.Window(ox, oy));
        if (view.Tab == AuctionTab.Search)
        {
            view.Name.DrawCaret(batch, font, AuctionLayout.NameRect(ox, oy));
            AuctionRow[] rows = view.Labels.Found;
            for (int i = 0; i < rows.Length && i < contents.Found.Count; i++)
            {
                if (!contents.Found[i].Own && contents.Found[i].Gold > gold)
                {
                    // Left of the price: the row cannot be paid for, and not only the button's colour says so.
                    RectangleF row = AuctionLayout.FoundRow(ox, oy, i);
                    float left = row.X + AuctionLayout.AmountRight - font.MeasureString(rows[i].Price, TextLayoutOptions.Default).Width;
                    UiGlyphs.DrawLacking(batch, new RectangleF(left - 14f, row.Y + 5f, 10f, 10f));
                }
            }

            return;
        }

        if (view.Tab != AuctionTab.Mine)
        {
            return;
        }

        view.Price.DrawCaret(batch, font, AuctionLayout.PriceRect(ox, oy));
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            ItemCell.DrawIcon(batch, art, AuctionLayout.BagRect(ox, oy, i), Cell(inventory, bag[i]), time, quality);
        }
    }

    private static void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldInventoryView inventory,
        AuctionContents contents,
        AuctionViewState view,
        ReadOnlySpan<ItemSlot> bag,
        float ox,
        float oy)
    {
        BitmapFont font = fonts.Ui;
        AuctionLabels labels = view.Labels;
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("auction.title"), ox + 16f, oy, AuctionLayout.PanelW - 300f);
        Right(spriteBatch, font, labels.Wallet, ox + AuctionLayout.PanelW - 52f, oy + 12f, UiPalette.TextWarm);
        for (int i = 0; i < s_tabKeys.Length; i++)
        {
            Center(spriteBatch, font, GameText.Get(s_tabKeys[i]), AuctionLayout.TabRect(ox, oy, i));
        }

        switch (view.Tab)
        {
            case AuctionTab.Search:
                view.Name.DrawText(spriteBatch, font, AuctionLayout.NameRect(ox, oy), GameText.Get("auction.search.name"));
                Center(spriteBatch, font, labels.Category, AuctionLayout.CategoryRect(ox, oy));
                Center(spriteBatch, font, labels.Tier, AuctionLayout.TierRect(ox, oy));
                Center(spriteBatch, font, labels.Sort, AuctionLayout.SortRect(ox, oy));
                Center(spriteBatch, font, GameText.Get("auction.previous"), AuctionLayout.PreviousRect(ox, oy));
                Center(spriteBatch, font, GameText.Get("auction.next"), AuctionLayout.NextRect(ox, oy));
                Center(spriteBatch, font, labels.Page, new RectangleF(ox + 120f, oy + 562f, AuctionLayout.PanelW - 240f, 26f));
                if (labels.Found.Length == 0)
                {
                    Center(spriteBatch, font, GameText.Get("auction.search.empty"), AuctionLayout.FoundRow(ox, oy, 2));
                }

                for (int i = 0; i < labels.Found.Length && i < contents.Found.Count; i++)
                {
                    RectangleF row = AuctionLayout.FoundRow(ox, oy, i);
                    AuctionRow line = labels.Found[i];
                    float ty = row.Y + 1f;
                    Write(spriteBatch, font, line.Item, row.X + AuctionLayout.ItemX, ty, UiPalette.TextPrimary);
                    Write(spriteBatch, font, line.Seller, row.X + AuctionLayout.SellerX, ty, UiPalette.TextMuted);
                    Write(spriteBatch, font, line.Time, row.X + AuctionLayout.TimeX, ty, UiPalette.TextMuted);
                    Right(spriteBatch, font, line.Price, row.X + AuctionLayout.AmountRight, ty, UiPalette.TextWarm);
                    string action = contents.Found[i].Own ? "auction.own" : view.ConfirmBuy == contents.Found[i].Id ? "auction.confirm" : "auction.buy";
                    Center(spriteBatch, font, GameText.Get(action), AuctionLayout.BuyRect(ox, oy, i));
                }

                break;
            case AuctionTab.Mine:
                Write(spriteBatch, font, labels.MineHeader, ox + 16f, oy + 74f, UiPalette.TextPrimary);
                for (int i = 0; i < labels.Mine.Length; i++)
                {
                    RectangleF row = AuctionLayout.MineRow(ox, oy, i);
                    AuctionRow line = labels.Mine[i];
                    float ty = row.Y + 1f;
                    Write(spriteBatch, font, line.Item, row.X + AuctionLayout.ItemX, ty, UiPalette.TextPrimary);
                    Write(spriteBatch, font, line.Time, row.X + AuctionLayout.TimeX, ty, UiPalette.TextMuted);
                    Right(spriteBatch, font, line.Price, row.X + AuctionLayout.AmountRight, ty, UiPalette.TextWarm);
                    string cancel = view.ConfirmCancel == contents.Mine[i].Id ? "auction.confirm" : "auction.cancel";
                    Center(spriteBatch, font, GameText.Get(cancel), AuctionLayout.CancelRect(ox, oy, i));
                }

                for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
                {
                    ItemCell.DrawText(spriteBatch, skin, fonts, AuctionLayout.BagRect(ox, oy, i), Cell(inventory, bag[i]));
                }

                RectangleF price = AuctionLayout.PriceRect(ox, oy);
                Write(spriteBatch, font, labels.Chosen, price.X, price.Y - 22f, UiPalette.TextWarm);
                view.Price.DrawText(spriteBatch, font, price, GameText.Get("auction.sell.price"));
                Write(spriteBatch, font, labels.Fee, price.X, AuctionLayout.SellLine(ox, oy, 0).Y, UiPalette.TextPrimary);
                Write(spriteBatch, font, labels.Tax, price.X, AuctionLayout.SellLine(ox, oy, 1).Y, UiPalette.TextPrimary);
                Write(spriteBatch, font, labels.Proceeds, price.X, AuctionLayout.SellLine(ox, oy, 2).Y, UiPalette.TextWarm);
                Center(spriteBatch, font, GameText.Get(view.ConfirmSell ? "auction.confirm" : "auction.sell.button"), AuctionLayout.SellRect(ox, oy));
                break;
            case AuctionTab.Claims:
            default:
                if (labels.Claims.Length == 0)
                {
                    Center(spriteBatch, font, GameText.Get("auction.claims.empty"), new RectangleF(ox + 16f, oy + 140f, AuctionLayout.PanelW - 32f, 20f));
                }

                for (int i = 0; i < labels.Claims.Length; i++)
                {
                    RectangleF row = AuctionLayout.ClaimRect(ox, oy, i);
                    Write(spriteBatch, font, labels.Claims[i].Item, row.X + 8f, row.Y + 1f, UiPalette.TextPrimary);
                    Center(spriteBatch, font, GameText.Get("auction.claim"), AuctionLayout.ClaimButton(ox, oy, i));
                }

                break;
        }
    }

    private static void Button(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, Vector2? mouse, bool pointerDown, UiButtonKind kind) =>
        UiButton.Draw(spriteBatch, skin, in rect, kind, UiButton.Resolve(in rect, mouse, pointerDown));

    private static void Write(SpriteBatch spriteBatch, BitmapFont font, string text, float x, float y, ColorRgba color)
    {
        if (text.Length > 0)
        {
            spriteBatch.DrawOutlinedString(font, text, new Vector2(x, y), color, UiPalette.TextOutline, 1, 1f);
        }
    }

    private static void Right(SpriteBatch spriteBatch, BitmapFont font, string text, float right, float y, ColorRgba color) =>
        Write(spriteBatch, font, text, right - font.MeasureString(text, TextLayoutOptions.Default).Width, y, color);

    private static void Center(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF rect) =>
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, text, in rect, UiPalette.TextPrimary, UiPalette.TextOutline);

    private static ItemCellState Cell(IWorldInventoryView inventory, in ItemSlot slot) => ItemCellState.Of(inventory.Items.Rules, in slot);

    private static bool Hovered(RectangleF rect, Vector2? mouse) => mouse.HasValue && rect.Contains(mouse.Value);
}
