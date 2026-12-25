// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>A new letter: recipient and message, the bag to attach from, and what goes with it and what it costs.</summary>
internal sealed class MailWritePage
{
    private const int PreviewLines = 4;

    private readonly ItemCellState[] _bag = new ItemCellState[PlayerInventoryLayout.BagLimit];
    private readonly ItemCellState[] _attached = new ItemCellState[MailLimits.MaxItems];

    public void Read(in HudWindowFrame f, in MailLayout layout, MailViewState view, ReadOnlySpan<ItemSlot> bag)
    {
        BagPane pane = layout.Bag;
        for (int i = 0; i < _bag.Length; i++)
        {
            bool hover = !bag[i].IsEmpty && f.Mouse is { } at && pane.SlotRect(i).Contains(at);
            _bag[i] = ItemCellState.Of(f.World.Items.Rules, in bag[i]) with
            {
                SetAside = view.Attached.Contains(i),
                Refused = bag[i].IsPerishable,
                Hover = hover,
            };
        }

        CellGrid grid = layout.Attached;
        for (int i = 0; i < _attached.Length; i++)
        {
            ItemSlot item = view.Attached[i] < 0 ? ItemSlot.Empty : bag[view.Attached[i]];
            bool hover = !item.IsEmpty && f.Mouse is { } at && grid.SlotRect(i).Contains(at);
            _attached[i] = ItemCellState.Of(f.World.Items.Rules, in item) with { Hover = hover };
        }
    }

    public void DrawSkin(in HudWindowFrame f, in MailLayout layout, MailViewState view, bool pointerDown)
    {
        Field(in f, layout.Recipient, view.Recipient);
        Field(in f, layout.Message, view.Message);
        layout.Bag.Draw(f.SpriteBatch, f.Skin, _bag);
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.SendCard);
        layout.Attached.Draw(f.SpriteBatch, f.Skin, _attached);
        Field(in f, layout.Gold, view.Gold);
        MoneyText.DrawSign(f.SpriteBatch, f.Skin, AmountAt(in f, layout.Cost(0), view.Labels.Postage), diamond: false);
        MoneyText.DrawSign(f.SpriteBatch, f.Skin, AmountAt(in f, layout.Cost(1), view.Labels.Total), diamond: false);
        RectangleF send = layout.Send;
        UiButton.Draw(f.SpriteBatch, f.Skin, in send, UiButtonKind.Primary, UiButton.Resolve(in send, f.Mouse, pointerDown));
    }

    public void DrawIcons(in HudWindowFrame f, in MailLayout layout)
    {
        layout.Bag.DrawIcons(f.Geometry, f.Art, _bag, f.AnimTime, f.Quality);
        layout.Attached.DrawIcons(f.Geometry, f.Art, _attached, f.AnimTime, f.Quality);
    }

    public void DrawText(
        in HudWindowFrame f, in MailLayout layout, MailViewState view, ReadOnlySpan<ItemSlot> bag, bool pointerDown)
    {
        RectangleF to = layout.Recipient;
        RectangleF message = layout.Message;
        MailWords.At(in f, GameText.Get("mail.to"), to.X, to.Y - 17f, UiPalette.TextMuted, UiMetrics.CaptionScale);
        MailWords.At(in f, GameText.Get("mail.message"), message.X, message.Y - 17f, UiPalette.TextMuted, UiMetrics.CaptionScale);
        UiTextField.DrawText(f.SpriteBatch, f.Skin, f.Font, to, view.Recipient, GameText.Get("mail.to.placeholder"));
        UiTextField.DrawText(f.SpriteBatch, f.Skin, f.Font, message, view.Message, GameText.Get("mail.message.placeholder"));

        // The box shows one line; a longer message is repeated, wrapped, under it.
        for (int i = 0; view.Labels.Preview.Count > 1 && i < view.Labels.Preview.Count && i < PreviewLines; i++)
        {
            MailWords.At(in f, view.Labels.Preview[i], message.X + UiMetrics.Space2, message.Bottom + 6f + (i * 18f), UiPalette.TextMuted);
        }

        layout.Bag.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _bag, bag[.._bag.Length]);
        RectangleF caption = layout.AttachedCaption;
        CaptionLine.Draw(f.SpriteBatch, f.Font, in caption, GameText.Get("mail.attached"));
        layout.Attached.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _attached);
        UiTextField.DrawText(f.SpriteBatch, f.Skin, f.Font, layout.Gold, view.Gold, GameText.Get("mail.attach_gold"));
        this.DrawCost(in f, layout.Cost(0), GameText.Get("mail.postage"), view.Labels.Postage, UiPalette.TextMuted);
        this.DrawCost(in f, layout.Cost(1), GameText.Get("mail.total"), view.Labels.Total, UiPalette.TextPrimary);
        RectangleF send = layout.Send;
        UiButton.DrawLabel(
            f.SpriteBatch, f.Font, GameText.Get(view.ConfirmSend ? "mail.confirm" : "mail.send"), in send,
            UiButton.Resolve(in send, f.Mouse, pointerDown));
    }

    private static void Field(in HudWindowFrame f, in RectangleF box, TextFieldBuffer field) =>
        UiTextField.Draw(f.SpriteBatch, f.Skin, box, field, f.Mouse is { } at && box.Contains(at));

    private static Vector2 AmountAt(in HudWindowFrame f, in RectangleF line, long gold) =>
        new(MathF.Floor(line.Right - MoneyText.Measure(f.Skin, f.Font, gold)), line.Y + (line.Height * 0.5f));

    private void DrawCost(in HudWindowFrame f, in RectangleF line, string label, long gold, ColorRgba color)
    {
        MailWords.At(in f, label, line.X, line.Y + 2f, color, UiMetrics.CaptionScale);
        MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, gold, AmountAt(in f, in line, gold), diamond: false);
    }
}
