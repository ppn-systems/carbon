// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Mail;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>
/// The letters of a page on the left: an envelope, sealed or open, with a parcel when something is in it, the sender and
/// the days left, and a bar at the edge of an unread one. The pager shows only when there is more than one page.
/// </summary>
internal sealed class MailInboxPage
{
    private const float EnvelopeWidth = 28f;
    private const float EnvelopeX = 24f;
    private const float TextX = 46f;
    private const float BarWidth = 3f;

    public void DrawSkin(in HudWindowFrame f, in MailLayout layout, MailContents contents, MailViewState view, bool pointerDown)
    {
        for (int i = 0; i < contents.Letters.Count && i < MailLimits.PageSize; i++)
        {
            RectangleF row = layout.Letter(i);
            UiRow.Draw(f.SpriteBatch, f.Skin, in row, f.Mouse is { } at && row.Contains(at), contents.Letters[i].Id == view.Selected);
            if (!contents.Letters[i].Read)
            {
                f.Skin.DrawFill(f.SpriteBatch, new RectangleF(row.X, row.Y + 2f, BarWidth, row.Height - 4f), UiPalette.Ember);
            }
        }

        if (Pages(contents) > 1)
        {
            UiPager.Draw(f.SpriteBatch, f.Skin, layout.Pager, contents.Page, Pages(contents), f.Mouse, pointerDown);
        }
    }

    public void DrawIcons(in HudWindowFrame f, in MailLayout layout, MailContents contents)
    {
        for (int i = 0; i < contents.Letters.Count && i < MailLimits.PageSize; i++)
        {
            RectangleF row = layout.Letter(i);
            MailEntry letter = contents.Letters[i];
            EnvelopeGlyph.Draw(
                f.Geometry, new Vector2(row.X + EnvelopeX, row.Center.Y + (letter.Read ? 3f : 0f)), EnvelopeWidth, letter.Read ? 1f : 0f,
                letter.HasContents);
        }
    }

    public void DrawText(in HudWindowFrame f, in MailLayout layout, MailContents contents, MailViewState view)
    {
        MailRow[] rows = view.Labels.Rows;
        for (int i = 0; i < rows.Length && i < contents.Letters.Count; i++)
        {
            RectangleF row = layout.Letter(i);
            float x = row.X + TextX;
            MailWords.At(in f, rows[i].Sender, x, row.Y + 5f, contents.Letters[i].Read ? UiPalette.TextPrimary : UiPalette.TextWarm);
            MailWords.At(in f, rows[i].Info, x, row.Y + 25f, UiPalette.TextMuted, UiMetrics.CaptionScale);
        }

        if (Pages(contents) > 1)
        {
            UiPager.DrawText(f.SpriteBatch, f.Font, layout.Pager, contents.Page, Pages(contents));
        }
    }

    public static int Pages(MailContents contents) => Math.Max(1, (contents.Total + MailLimits.PageSize - 1) / MailLimits.PageSize);
}
