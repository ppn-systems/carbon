// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Abstractions.Configuration;
using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>Draws the mail window (ADR-110): frames, icons, then words.</summary>
public static class MailModalWidget
{
    private static readonly string[] s_tabKeys = ["mail.tab.inbox", "mail.tab.write"];

    /// <summary>Draws the window.</summary>
    public static void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IVectorArtLibrary? art,
        Matrix4x4 screenProj,
        IWorldInventoryView inventory,
        MailContents contents,
        MailViewState view,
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
        (float ox, float oy) = MailLayout.Origin(viewportWidth, viewportHeight);
        view.Labels.Refresh(contents, view, inventory, font);
        MailEntry? opened = MailLabels.Opened(contents, view);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, inventory, contents, view, opened, bag, ox, oy, mouse, pointerDown);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        DrawGeometry(geometryBatch, font, art, inventory, view, opened, bag, ox, oy, time, quality);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawText(spriteBatch, skin, fonts, inventory, contents, view, opened, bag, ox, oy);
        spriteBatch.End();
    }

    private static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView inventory,
        MailContents contents,
        MailViewState view,
        MailEntry? opened,
        ReadOnlySpan<ItemSlot> bag,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown)
    {
        RectangleF close = MailLayout.CloseRect(ox, oy);
        UiWindowFrame.Draw(spriteBatch, skin, MailLayout.Window(ox, oy), UiButton.Resolve(in close, mouse, pointerDown));
        for (int i = 0; i < s_tabKeys.Length; i++)
        {
            Button(spriteBatch, skin, MailLayout.TabRect(ox, oy, i), mouse, pointerDown, (int)view.Tab == i ? UiButtonKind.Primary : UiButtonKind.Secondary);
        }

        if (view.Tab == MailTab.Inbox)
        {
            for (int i = 0; i < contents.Letters.Count && i < MailLimits.PageSize; i++)
            {
                RectangleF row = MailLayout.LetterRect(ox, oy, i);
                UiSurface.DrawCard(spriteBatch, skin, row);
                if (contents.Letters[i].Id == view.Selected)
                {
                    skin.DrawOutline(spriteBatch, in row, UiPalette.Ember);
                }
            }

            UiSurface.DrawCard(spriteBatch, skin, MailLayout.DetailRect(ox, oy));
            Button(spriteBatch, skin, MailLayout.PreviousRect(ox, oy), mouse, pointerDown, UiButtonKind.Secondary);
            Button(spriteBatch, skin, MailLayout.NextRect(ox, oy), mouse, pointerDown, UiButtonKind.Secondary);
            if (opened is null)
            {
                return;
            }

            for (int i = 0; i < opened.Items.Count; i++)
            {
                RectangleF rect = MailLayout.DetailSlot(ox, oy, i);
                ItemCell.Draw(spriteBatch, skin, in rect, Cell(inventory, opened.Items[i]) with { Hover = Hovered(rect, mouse) });
            }

            // A letter from the game has nobody to answer.
            if (opened.Sender.Length > 0)
            {
                Button(spriteBatch, skin, MailLayout.ReplyRect(ox, oy), mouse, pointerDown, UiButtonKind.Secondary);
            }

            Button(
                spriteBatch, skin, opened.HasContents ? MailLayout.ClaimRect(ox, oy) : MailLayout.DeleteRect(ox, oy), mouse, pointerDown,
                opened.HasContents ? UiButtonKind.Primary : UiButtonKind.Danger);
            return;
        }

        view.Recipient.DrawSkin(spriteBatch, skin, MailLayout.RecipientRect(ox, oy), Hovered(MailLayout.RecipientRect(ox, oy), mouse));
        view.Message.DrawSkin(spriteBatch, skin, MailLayout.MessageRect(ox, oy), Hovered(MailLayout.MessageRect(ox, oy), mouse));
        view.Gold.DrawSkin(spriteBatch, skin, MailLayout.GoldRect(ox, oy), Hovered(MailLayout.GoldRect(ox, oy), mouse));
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RectangleF rect = MailLayout.BagRect(ox, oy, i);
            ItemCell.Draw(spriteBatch, skin, in rect, Cell(inventory, bag[i]) with { SetAside = view.Attached.Contains(i), Hover = Hovered(rect, mouse) && !bag[i].IsEmpty });
        }

        for (int i = 0; i < MailLimits.MaxItems; i++)
        {
            RectangleF rect = MailLayout.AttachedRect(ox, oy, i);
            ItemSlot attached = view.Attached[i] < 0 ? ItemSlot.Empty : bag[view.Attached[i]];
            ItemCell.Draw(spriteBatch, skin, in rect, Cell(inventory, attached) with { Hover = Hovered(rect, mouse) && !attached.IsEmpty });
        }

        Button(spriteBatch, skin, MailLayout.SendRect(ox, oy), mouse, pointerDown, UiButtonKind.Primary);
    }

    private static void DrawGeometry(
        GeometryBatch batch, BitmapFont font, IVectorArtLibrary? art, IWorldInventoryView inventory, MailViewState view, MailEntry? opened,
        ReadOnlySpan<ItemSlot> bag, float ox, float oy, float time, GraphicsQuality quality)
    {
        UiWindowFrame.DrawCloseGlyph(batch, MailLayout.Window(ox, oy));
        if (view.Tab == MailTab.Inbox)
        {
            for (int i = 0; opened is not null && i < opened.Items.Count; i++)
            {
                ItemCell.DrawIcon(batch, art, MailLayout.DetailSlot(ox, oy, i), Cell(inventory, opened.Items[i]), time, quality);
            }

            return;
        }

        view.Recipient.DrawCaret(batch, font, MailLayout.RecipientRect(ox, oy));
        view.Message.DrawCaret(batch, font, MailLayout.MessageRect(ox, oy));
        view.Gold.DrawCaret(batch, font, MailLayout.GoldRect(ox, oy));
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            ItemCell.DrawIcon(batch, art, MailLayout.BagRect(ox, oy, i), Cell(inventory, bag[i]), time, quality);
        }

        for (int i = 0; i < MailLimits.MaxItems; i++)
        {
            if (view.Attached[i] >= 0)
            {
                ItemCell.DrawIcon(batch, art, MailLayout.AttachedRect(ox, oy, i), Cell(inventory, bag[view.Attached[i]]), time, quality);
            }
        }
    }

    private static void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldInventoryView inventory,
        MailContents contents,
        MailViewState view,
        MailEntry? opened,
        ReadOnlySpan<ItemSlot> bag,
        float ox,
        float oy)
    {
        BitmapFont font = fonts.Ui;
        MailLabels labels = view.Labels;
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("mail.title"), ox + 16f, oy, MailLayout.PanelW - 72f);
        for (int i = 0; i < s_tabKeys.Length; i++)
        {
            Center(spriteBatch, font, GameText.Get(s_tabKeys[i]), MailLayout.TabRect(ox, oy, i));
        }

        if (view.Tab == MailTab.Inbox)
        {
            if (labels.Rows.Length == 0)
            {
                Center(spriteBatch, font, GameText.Get("mail.empty"), MailLayout.LetterRect(ox, oy, 2));
            }

            for (int i = 0; i < labels.Rows.Length && i < contents.Letters.Count; i++)
            {
                RectangleF row = MailLayout.LetterRect(ox, oy, i);
                bool unread = !contents.Letters[i].Read;
                Write(spriteBatch, font, labels.Rows[i].Sender, row.X + 10f, row.Y + 6f, unread ? UiPalette.TextWarm : UiPalette.TextPrimary);
                Write(spriteBatch, font, labels.Rows[i].Info, row.X + 10f, row.Y + 28f, UiPalette.TextMuted);
            }

            Center(spriteBatch, font, GameText.Get("mail.previous"), MailLayout.PreviousRect(ox, oy));
            Center(spriteBatch, font, GameText.Get("mail.next"), MailLayout.NextRect(ox, oy));
            Center(spriteBatch, font, labels.Page, new RectangleF(ox + 108f, oy + 552f, 66f, 28f));
            RectangleF detail = MailLayout.DetailRect(ox, oy);
            if (opened is null)
            {
                Center(spriteBatch, font, GameText.Get("mail.choose"), detail);
                return;
            }

            Write(spriteBatch, font, labels.From, detail.X + 14f, detail.Y + 12f, UiPalette.TextWarm);
            if (opened.Sender.Length > 0)
            {
                Center(spriteBatch, font, GameText.Get("mail.reply"), MailLayout.ReplyRect(ox, oy));
            }

            Write(spriteBatch, font, labels.Time, detail.X + 14f, detail.Y + 36f, UiPalette.TextMuted);
            for (int i = 0; i < labels.Body.Count; i++)
            {
                Write(spriteBatch, font, labels.Body[i], detail.X + 14f, detail.Y + 72f + (i * 22f), UiPalette.TextPrimary);
            }

            for (int i = 0; i < opened.Items.Count; i++)
            {
                ItemCell.DrawText(spriteBatch, skin, fonts, MailLayout.DetailSlot(ox, oy, i), Cell(inventory, opened.Items[i]));
            }

            Write(spriteBatch, font, labels.Gold, detail.X + 14f, oy + 430f, UiPalette.TextWarm);
            Center(
                spriteBatch, font, GameText.Get(opened.HasContents ? "mail.claim" : "mail.delete"),
                opened.HasContents ? MailLayout.ClaimRect(ox, oy) : MailLayout.DeleteRect(ox, oy));
            return;
        }

        RectangleF to = MailLayout.RecipientRect(ox, oy);
        RectangleF message = MailLayout.MessageRect(ox, oy);
        RectangleF gold = MailLayout.GoldRect(ox, oy);
        Write(spriteBatch, font, GameText.Get("mail.to"), to.X, to.Y - 22f, UiPalette.TextMuted);
        Write(spriteBatch, font, GameText.Get("mail.message"), message.X, message.Y - 22f, UiPalette.TextMuted);
        view.Recipient.DrawText(spriteBatch, font, to, GameText.Get("mail.to.placeholder"));
        view.Message.DrawText(spriteBatch, font, message, GameText.Get("mail.message.placeholder"));
        // The box shows one line; a longer message is repeated, wrapped, under it.
        for (int i = 0; labels.Preview.Count > 1 && i < labels.Preview.Count && i < 4; i++)
        {
            Write(spriteBatch, font, labels.Preview[i], message.X + 8f, message.Bottom + 8f + (i * 20f), UiPalette.TextMuted);
        }

        Write(spriteBatch, font, GameText.Get("mail.bag"), ox + 16f, oy + 292f, UiPalette.TextMuted);
        Write(spriteBatch, font, GameText.Get("mail.attached"), gold.X, oy + 292f, UiPalette.TextMuted);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            ItemCell.DrawText(spriteBatch, skin, fonts, MailLayout.BagRect(ox, oy, i), Cell(inventory, bag[i]));
        }

        for (int i = 0; i < MailLimits.MaxItems; i++)
        {
            int slot = view.Attached[i];
            ItemCell.DrawText(spriteBatch, skin, fonts, MailLayout.AttachedRect(ox, oy, i), Cell(inventory, slot < 0 ? ItemSlot.Empty : bag[slot]));
        }

        Write(spriteBatch, font, GameText.Get("mail.attach_gold"), gold.X, gold.Y - 22f, UiPalette.TextMuted);
        view.Gold.DrawText(spriteBatch, font, gold, "0");
        Write(spriteBatch, font, labels.Postage, gold.X, MailLayout.CostLine(ox, oy, 0).Y, UiPalette.TextPrimary);
        Write(spriteBatch, font, labels.Total, gold.X, MailLayout.CostLine(ox, oy, 1).Y, UiPalette.TextWarm);
        Center(spriteBatch, font, GameText.Get(view.ConfirmSend ? "mail.confirm" : "mail.send"), MailLayout.SendRect(ox, oy));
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

    private static void Center(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF rect) =>
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, text, in rect, UiPalette.TextPrimary, UiPalette.TextOutline);

    private static bool Hovered(RectangleF rect, Vector2? mouse) => mouse.HasValue && rect.Contains(mouse.Value);

    private static ItemCellState Cell(IWorldInventoryView inventory, in ItemSlot slot) => ItemCellState.Of(inventory.Items.Rules, in slot);
}
