// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>
/// The opened letter: who wrote it, its text, the attachments and gold, and one button, ember Claim while there is
/// something to take and a plain Delete, in another place, afterwards.
/// </summary>
internal sealed class MailLetterCard
{
    private readonly ItemCellState[] _cells = new ItemCellState[MailLimits.MaxItems];
    private int _count;

    public void Read(in HudWindowFrame f, in MailLayout layout, MailEntry? opened)
    {
        _count = opened is null ? 0 : System.Math.Min(opened.Items.Count, _cells.Length);
        CellGrid grid = layout.Attachments;
        for (int i = 0; i < _count; i++)
        {
            _cells[i] = ItemCellState.Of(f.World.Items.Rules, opened!.Items[i]) with { Hover = f.Mouse is { } at && grid.SlotRect(i).Contains(at) };
        }
    }

    public void DrawSkin(in HudWindowFrame f, in MailLayout layout, MailEntry? opened, bool pointerDown)
    {
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.Detail);
        if (opened is null)
        {
            return;
        }

        layout.Attachments.Draw(f.SpriteBatch, f.Skin, _cells.AsSpan(0, _count));
        if (opened.Gold > 0L)
        {
            MoneyText.DrawSign(f.SpriteBatch, f.Skin, GoldAt(layout.LetterGold), diamond: false);
        }

        // A letter from the game has nobody to answer.
        if (opened.Sender.Length > 0)
        {
            RectangleF reply = layout.Reply;
            UiButton.Draw(f.SpriteBatch, f.Skin, in reply, UiButtonKind.Secondary, UiButton.Resolve(in reply, f.Mouse, pointerDown));
        }

        RectangleF action = Action(in layout, opened);
        UiButton.Draw(
            f.SpriteBatch, f.Skin, in action, opened.HasContents ? UiButtonKind.Primary : UiButtonKind.Secondary,
            UiButton.Resolve(in action, f.Mouse, pointerDown));
    }

    public void DrawIcons(in HudWindowFrame f, in MailLayout layout) =>
        layout.Attachments.DrawIcons(f.Geometry, f.Art, _cells.AsSpan(0, _count), f.AnimTime, f.Quality);

    public void DrawText(in HudWindowFrame f, in MailLayout layout, MailViewState view, MailEntry? opened, bool pointerDown)
    {
        RectangleF card = layout.Detail;
        if (opened is null)
        {
            MailWords.Center(in f, GameText.Get("mail.choose"), in card, UiPalette.TextMuted);
            return;
        }

        float x = card.X + UiMetrics.CardInset;
        MailWords.At(in f, view.Labels.From, x, card.Y + 10f, UiPalette.TextWarm);
        MailWords.At(in f, view.Labels.Time, x, card.Y + 32f, UiPalette.TextMuted, UiMetrics.CaptionScale);
        for (int i = 0; i < view.Labels.Body.Count; i++)
        {
            MailWords.At(in f, view.Labels.Body[i], x, card.Y + 58f + (i * 20f), UiPalette.TextPrimary);
        }

        layout.Attachments.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _cells.AsSpan(0, _count));
        if (opened.Gold > 0L)
        {
            MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, opened.Gold, GoldAt(layout.LetterGold), diamond: false);
        }

        if (opened.Sender.Length > 0)
        {
            RectangleF reply = layout.Reply;
            UiButton.DrawLabel(f.SpriteBatch, f.Font, GameText.Get("mail.reply"), in reply, UiButton.Resolve(in reply, f.Mouse, pointerDown));
        }

        RectangleF action = Action(in layout, opened);
        UiButton.DrawLabel(
            f.SpriteBatch, f.Font, GameText.Get(opened.HasContents ? "mail.claim" : "mail.delete"), in action,
            UiButton.Resolve(in action, f.Mouse, pointerDown));
    }

    /// <summary>The one button the opened letter has.</summary>
    public static RectangleF Action(in MailLayout layout, MailEntry opened) => opened.HasContents ? layout.Claim : layout.Delete;

    private static Vector2 GoldAt(in RectangleF line) => new(line.X, line.Y + (line.Height * 0.5f));
}
