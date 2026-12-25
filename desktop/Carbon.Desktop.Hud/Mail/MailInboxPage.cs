// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>The letters of a page on the left: sender over time left, unread in the warm colour, and the pager below.</summary>
internal sealed class MailInboxPage
{
    public void DrawSkin(in HudWindowFrame f, in MailLayout layout, MailContents contents, MailViewState view, bool pointerDown)
    {
        for (int i = 0; i < contents.Letters.Count && i < MailLimits.PageSize; i++)
        {
            RectangleF row = layout.Letter(i);
            UiRow.Draw(f.SpriteBatch, f.Skin, in row, f.Mouse is { } at && row.Contains(at), contents.Letters[i].Id == view.Selected);
        }

        UiPager.Draw(f.SpriteBatch, f.Skin, layout.Pager, contents.Page, Pages(contents), f.Mouse, pointerDown);
    }

    public void DrawText(in HudWindowFrame f, in MailLayout layout, MailContents contents, MailViewState view)
    {
        MailRow[] rows = view.Labels.Rows;
        if (rows.Length == 0)
        {
            MailWords.Center(in f, GameText.Get("mail.empty"), layout.Letter(2), UiPalette.TextMuted);
        }

        for (int i = 0; i < rows.Length && i < contents.Letters.Count; i++)
        {
            RectangleF row = layout.Letter(i);
            float x = row.X + UiMetrics.Space2;
            MailWords.At(in f, rows[i].Sender, x, row.Y + 5f, contents.Letters[i].Read ? UiPalette.TextPrimary : UiPalette.TextWarm);
            MailWords.At(in f, rows[i].Info, x, row.Y + 25f, UiPalette.TextMuted, UiMetrics.CaptionScale);
        }

        UiPager.DrawText(f.SpriteBatch, f.Font, layout.Pager, contents.Page, Pages(contents));
    }

    private static int Pages(MailContents contents) => Math.Max(1, (contents.Total + MailLimits.PageSize - 1) / MailLimits.PageSize);
}
