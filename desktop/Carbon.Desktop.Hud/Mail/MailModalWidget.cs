// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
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
        BitmapFont font,
        IVectorArtLibrary? art,
        Matrix4x4 screenProj,
        IWorldInventoryView inventory,
        MailContents contents,
        MailViewState view,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentNullException.ThrowIfNull(view);

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        (float ox, float oy) = MailLayout.Origin(viewportWidth, viewportHeight);
        view.Labels.Refresh(contents, view, inventory, font);
        MailEntry? opened = MailLabels.Opened(contents, view);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, contents, view, opened, bag, ox, oy, mouse, pointerDown);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        DrawGeometry(geometryBatch, font, art, view, opened, bag, ox, oy);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawText(spriteBatch, font, contents, view, opened, bag, ox, oy);
        spriteBatch.End();
    }

    private static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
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
                UiSurface.DrawSlot(spriteBatch, skin, in rect, false, Hovered(rect, mouse), default);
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
            bool chosen = view.Attached.Contains(i);
            UiSurface.DrawSlot(spriteBatch, skin, in rect, bag[i].IsEmpty, Hovered(rect, mouse) && !bag[i].IsEmpty, chosen ? UiPalette.Ember : default);
        }

        for (int i = 0; i < MailLimits.MaxItems; i++)
        {
            RectangleF rect = MailLayout.AttachedRect(ox, oy, i);
            UiSurface.DrawSlot(spriteBatch, skin, in rect, view.Attached[i] < 0, Hovered(rect, mouse) && view.Attached[i] >= 0, default);
        }

        Button(spriteBatch, skin, MailLayout.SendRect(ox, oy), mouse, pointerDown, UiButtonKind.Primary);
    }

    private static void DrawGeometry(
        GeometryBatch batch, BitmapFont font, IVectorArtLibrary? art, MailViewState view, MailEntry? opened, ReadOnlySpan<ItemSlot> bag,
        float ox, float oy)
    {
        UiWindowFrame.DrawCloseGlyph(batch, MailLayout.Window(ox, oy));
        if (view.Tab == MailTab.Inbox)
        {
            for (int i = 0; opened is not null && i < opened.Items.Count; i++)
            {
                DrawIcon(batch, art, opened.Items[i], MailLayout.DetailSlot(ox, oy, i));
            }

            return;
        }

        view.Recipient.DrawCaret(batch, font, MailLayout.RecipientRect(ox, oy));
        view.Message.DrawCaret(batch, font, MailLayout.MessageRect(ox, oy));
        view.Gold.DrawCaret(batch, font, MailLayout.GoldRect(ox, oy));
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            DrawIcon(batch, art, bag[i], MailLayout.BagRect(ox, oy, i));
        }

        for (int i = 0; i < MailLimits.MaxItems; i++)
        {
            if (view.Attached[i] >= 0)
            {
                DrawIcon(batch, art, bag[view.Attached[i]], MailLayout.AttachedRect(ox, oy, i));
            }
        }
    }

    private static void DrawIcon(GeometryBatch batch, IVectorArtLibrary? art, ItemSlot item, RectangleF slot)
    {
        if (art is not null && !item.IsEmpty && art.TryGetItem(item.ItemId, out CompiledItemVectorArt? icon))
        {
            Vector2 center = new(slot.X + (slot.Width * 0.5f), slot.Y + (slot.Height * 0.5f));
            ItemTierBackdrop.Draw(batch, icon, center, slot.Width);
            VectorRigRenderer.DrawItemIcon(batch, icon, center, 26f);
        }
    }

    private static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        MailContents contents,
        MailViewState view,
        MailEntry? opened,
        ReadOnlySpan<ItemSlot> bag,
        float ox,
        float oy)
    {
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
                DrawCount(spriteBatch, font, opened.Items[i].Quantity, MailLayout.DetailSlot(ox, oy, i));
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
            DrawCount(spriteBatch, font, bag[i].IsEmpty ? 0 : bag[i].Quantity, MailLayout.BagRect(ox, oy, i));
        }

        for (int i = 0; i < MailLimits.MaxItems; i++)
        {
            int slot = view.Attached[i];
            DrawCount(spriteBatch, font, slot < 0 || bag[slot].IsEmpty ? 0 : bag[slot].Quantity, MailLayout.AttachedRect(ox, oy, i));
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

    private static void DrawCount(SpriteBatch spriteBatch, BitmapFont font, int count, RectangleF slot)
    {
        Span<char> buffer = stackalloc char[16];
        if (count <= 1 || !count.TryFormat(buffer, out int length, provider: CultureInfo.InvariantCulture))
        {
            return;
        }

        ReadOnlySpan<char> text = buffer[..length];
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default);
        spriteBatch.DrawOutlinedString(
            font, text, new Vector2(slot.Right - size.Width - 3f, slot.Bottom - size.Height - 1f), UiPalette.TextPrimary, UiPalette.TextOutline, 1, 1f);
    }

    private static bool Hovered(RectangleF rect, Vector2? mouse) => mouse.HasValue && rect.Contains(mouse.Value);
}
