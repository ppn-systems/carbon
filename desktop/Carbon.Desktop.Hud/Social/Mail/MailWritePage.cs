// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Contracts.Items.Mail;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>
/// A new letter: the bag and what goes with it on the left, on the right the recipient, the message as it will read, and
/// Send, which is off without a recipient and says so.
/// </summary>
internal sealed class MailWritePage
{
    private readonly IWorldInventoryView _inventory;

    internal MailWritePage(IWorldInventoryView inventory) => _inventory = inventory;

    private const float LineHeight = 20f;

    private readonly ItemCellState[] _bag = new ItemCellState[PlayerInventoryLayout.BagLimit];
    private readonly ItemCellState[] _attached = new ItemCellState[MailLimits.MaxItems];

    /// <summary>Gets whether the letter has somebody to go to.</summary>
    public static bool HasRecipient(MailViewState view) => view.Recipient.Text.AsSpan().Trim().Length > 0;

    public void Read(in HudWindowFrame f, in MailLayout layout, MailViewState view, ReadOnlySpan<ItemSlot> bag)
    {
        BagPane pane = layout.Bag;
        for (int i = 0; i < _bag.Length; i++)
        {
            bool hover = !bag[i].IsEmpty && f.Mouse is { } at && pane.SlotRect(i).Contains(at);
            _bag[i] = ItemCellState.Of(_inventory.Items.Rules, in bag[i]) with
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
            _attached[i] = ItemCellState.Of(_inventory.Items.Rules, in item) with { Hover = hover };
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
        this.DrawCaret(in f, layout.Message, view);
        RectangleF send = layout.Send;
        UiButton.Draw(f.SpriteBatch, f.Skin, in send, UiButtonKind.Primary, SendState(in f, in send, view, pointerDown));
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
        if (view.Message.Text.Length == 0)
        {
            MailWords.At(in f, GameText.Get("mail.message.placeholder"), message.X + UiMetrics.Space3, message.Y + UiMetrics.Space2, UiPalette.TextMuted);
        }

        for (int i = 0; i < view.Labels.Written.Count; i++)
        {
            MailWords.At(in f, view.Labels.Written[i], message.X + UiMetrics.Space3, message.Y + UiMetrics.Space2 + (i * LineHeight), UiPalette.TextPrimary);
        }

        layout.Bag.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _bag, bag[.._bag.Length]);
        RectangleF caption = layout.AttachedCaption;
        CaptionLine.Draw(f.SpriteBatch, f.Font, in caption, GameText.Get("mail.attached"));
        layout.Attached.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _attached);
        UiTextField.DrawText(f.SpriteBatch, f.Skin, f.Font, layout.Gold, view.Gold, GameText.Get("mail.attach_gold"));
        DrawCost(in f, layout.Cost(0), GameText.Get("mail.postage"), view.Labels.Postage, UiPalette.TextMuted);
        DrawCost(in f, layout.Cost(1), GameText.Get("mail.total"), view.Labels.Total, UiPalette.TextPrimary);
        if (!HasRecipient(view))
        {
            MailWords.Center(in f, GameText.Get("mail.need_recipient"), layout.SendReason, UiPalette.TextWarm);
        }

        RectangleF send = layout.Send;
        UiButton.DrawLabel(
            f.SpriteBatch, f.Font, GameText.Get(view.ConfirmSend ? "mail.confirm" : "mail.send"), in send,
            SendState(in f, in send, view, pointerDown));
    }

    private static UiButtonState SendState(in HudWindowFrame f, in RectangleF send, MailViewState view, bool pointerDown) =>
        UiButton.Resolve(in send, f.Mouse, pointerDown, HasRecipient(view));

    private static void Field(in HudWindowFrame f, in RectangleF box, TextFieldBuffer field) =>
        UiTextField.Draw(f.SpriteBatch, f.Skin, box, field, f.Mouse is { } at && box.Contains(at));

    private static Vector2 AmountAt(in HudWindowFrame f, in RectangleF line, long gold) =>
        new(MathF.Floor(line.Right - MoneyText.Measure(f.Skin, f.Font, gold)), line.Y + (line.Height * 0.5f));

    private static void DrawCost(in HudWindowFrame f, in RectangleF line, string label, long gold, ColorRgba color)
    {
        MailWords.At(in f, label, line.X, line.Y + 2f, color, UiMetrics.CaptionScale);
        MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, gold, AmountAt(in f, in line, gold), diamond: false);
    }

    // The caret stands after the last word of the last line.
    private void DrawCaret(in HudWindowFrame f, in RectangleF message, MailViewState view)
    {
        if (!view.Message.CaretShows)
        {
            return;
        }

        int last = view.Labels.Written.Count - 1;
        float width = last < 0 ? 0f : f.Font.MeasureString(view.Labels.Written[last], TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
        float y = message.Y + UiMetrics.Space2 + (Math.Max(0, last) * LineHeight);
        f.Skin.DrawFill(f.SpriteBatch, new RectangleF(MathF.Floor(message.X + UiMetrics.Space3 + width + 1f), y, 2f, 16f), UiPalette.TextPrimary);
    }
}
