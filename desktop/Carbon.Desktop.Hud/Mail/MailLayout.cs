// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>Where the parts of the mail window are (ADR-110), for drawing, hit testing and keyboard focus.</summary>
internal readonly record struct MailLayout(Vector2 Origin)
{
    public const float Width = 660f;
    public const float Height = 500f;
    public const int TabCount = 2;

    private const float InnerWidth = Width - (2f * UiMetrics.WindowInset);
    private const float ListWidth = 250f;
    private const float PageTop = UiMetrics.WindowContentTop + UiTabStrip.Height + UiMetrics.Space2;
    private const float LetterHeight = ItemRow.Height;
    private const float LowerTop = Height - UiMetrics.WindowInset - 210f;
    private const float LowerHeight = 210f;
    private const float SendWidth = InnerWidth - 380f - UiMetrics.Space2;
    private const float ActionWidth = 168f;
    private const float ButtonHeight = 32f;

    public RectangleF Window => new(this.Origin.X, this.Origin.Y, Width, Height);

    public RectangleF Close => UiWindowFrame.CloseRect(this.Window);

    public RectangleF Tabs => new(this.Left, this.Origin.Y + UiMetrics.WindowContentTop, InnerWidth, UiTabStrip.Height);

    public RectangleF Pager => new(this.Left + 55f, this.Origin.Y + Height - UiMetrics.WindowInset - UiPager.Height, 140f, UiPager.Height);

    public RectangleF Detail => new(
        this.Left + ListWidth + UiMetrics.Space2, this.Origin.Y + PageTop,
        InnerWidth - ListWidth - UiMetrics.Space2, Height - UiMetrics.WindowInset - PageTop);

    public RectangleF Reply => new(this.Detail.Right - UiMetrics.CardInset - 92f, this.Detail.Y + 8f, 92f, 26f);

    public RectangleF Claim => new(
        this.Detail.Right - UiMetrics.CardInset - ActionWidth, this.Detail.Bottom - UiMetrics.CardInset - ButtonHeight,
        ActionWidth, ButtonHeight);

    /// <summary>
    /// Not where <see cref="Claim"/> is: a second press on Claim, landing after the answer arrived, must not delete the letter.
    /// </summary>
    public RectangleF Delete => this.Claim with { X = this.Detail.X + UiMetrics.CardInset };

    public RectangleF LetterGold => new(this.Detail.X + UiMetrics.CardInset, this.Claim.Y - 28f, 200f, 20f);

    public CellGrid Attachments => new(
        new Vector2(this.Detail.X + UiMetrics.CardInset, this.LetterGold.Y - UiMetrics.Space2 - ItemCell.Side(ItemCellSize.Medium)),
        ItemCellSize.Medium, MailLimits.MaxItems, MailLimits.MaxItems);

    public RectangleF Recipient => new(this.Left, this.Origin.Y + PageTop + 18f, 300f, UiTextField.Height);

    public RectangleF Message => new(this.Left, this.Recipient.Bottom + 26f, InnerWidth, UiTextField.Height);

    public BagPane Bag => new(this.Origin + new Vector2(UiMetrics.WindowInset, LowerTop), ItemCellSize.Small);

    public RectangleF SendCard => new(this.Left + InnerWidth - SendWidth, this.Origin.Y + LowerTop, SendWidth, LowerHeight);

    public RectangleF AttachedCaption => new(
        this.SendCard.X + UiMetrics.CardInset, this.SendCard.Y + UiMetrics.CardInset, SendWidth - (2f * UiMetrics.CardInset), 18f);

    public CellGrid Attached => new(
        new Vector2(this.AttachedCaption.X, this.AttachedCaption.Bottom + 2f), ItemCellSize.Small, MailLimits.MaxItems, MailLimits.MaxItems);

    public RectangleF Gold => new(this.AttachedCaption.X, this.Attached.Origin.Y + ItemCell.Small + UiMetrics.Space2, this.AttachedCaption.Width, UiTextField.Height);

    public RectangleF Send => new(
        this.AttachedCaption.X, this.SendCard.Bottom - UiMetrics.CardInset - ButtonHeight, this.AttachedCaption.Width, ButtonHeight);

    private float Left => this.Origin.X + UiMetrics.WindowInset;

    public static MailLayout For(int viewportWidth, int viewportHeight) =>
        new(new Vector2(MathF.Floor((viewportWidth - Width) * 0.5f), MathF.Floor((viewportHeight - Height) * 0.5f)));

    /// <summary>Row <paramref name="row"/> of the letter list.</summary>
    public RectangleF Letter(int row) => new(this.Left, this.Origin.Y + PageTop + (row * ItemRow.Pitch), ListWidth, LetterHeight);

    /// <summary>Postage (0) or what the wallet pays (1).</summary>
    public RectangleF Cost(int line) => new(this.Gold.X, this.Gold.Bottom + 6f + (line * 18f), this.Gold.Width, 18f);

    /// <summary>What is at <paramref name="point"/> on <paramref name="tab"/>; <paramref name="index"/> is the row, slot or tab.</summary>
    public MailTarget HitTest(Vector2 point, MailTab tab, out int index)
    {
        index = 0;
        if (this.Close.Contains(point))
        {
            return MailTarget.Close;
        }

        int hit = UiTabStrip.HitTest(this.Tabs, TabCount, point);
        if (hit >= 0)
        {
            index = hit;
            return MailTarget.Tab;
        }

        return tab == MailTab.Inbox ? this.HitInbox(point, out index) : this.HitWrite(point, out index);
    }

    private MailTarget HitInbox(Vector2 point, out int index)
    {
        for (index = 0; index < MailLimits.PageSize; index++)
        {
            if (this.Letter(index).Contains(point))
            {
                return MailTarget.Letter;
            }
        }

        index = 0;
        return this.Claim.Contains(point) ? MailTarget.Claim
            : this.Delete.Contains(point) ? MailTarget.Delete
            : this.Reply.Contains(point) ? MailTarget.Reply
            : UiPager.PreviousRect(this.Pager).Contains(point) ? MailTarget.Previous
            : UiPager.NextRect(this.Pager).Contains(point) ? MailTarget.Next
            : MailTarget.None;
    }

    private MailTarget HitWrite(Vector2 point, out int index)
    {
        if (this.Bag.TryHit(point, out index))
        {
            return MailTarget.BagSlot;
        }

        if (this.Attached.TryHit(point, out index))
        {
            return MailTarget.Attached;
        }

        index = 0;
        return this.Recipient.Contains(point) ? MailTarget.Recipient
            : this.Message.Contains(point) ? MailTarget.Message
            : this.Gold.Contains(point) ? MailTarget.Gold
            : this.Send.Contains(point) ? MailTarget.Send
            : MailTarget.None;
    }
}
