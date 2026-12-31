// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Mail;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>Where the parts of the mail window are (ADR-110), for drawing, hit testing and keyboard focus.</summary>
internal readonly record struct MailLayout(Vector2 Origin)
{
    public const float Width = 760f;
    public const float Height = 520f;
    public const int TabCount = 2;
    public const float RowHeight = 44f;

    private const float RowPitch = 46f;
    private const float InnerWidth = Width - (2f * UiMetrics.WindowInset);
    private const float ListWidth = 264f;
    private const float PageTop = UiMetrics.WindowContentTop + UiTabStrip.Height + UiMetrics.Space2;
    private const float ShelfHeight = 104f;
    private const float ActionWidth = 168f;
    private const float ButtonHeight = 36f;
    private const float BagWidth = (BagGrid.Columns * ItemCell.Small) + ((BagGrid.Columns - 1) * ItemCell.Gap) + (2f * UiMetrics.CardInset);

    public RectangleF Window => new(this.Origin.X, this.Origin.Y, Width, Height);

    public RectangleF Close => UiWindowFrame.CloseRect(this.Window);

    public RectangleF Tabs => new(this.Left, this.Origin.Y + UiMetrics.WindowContentTop, InnerWidth, UiTabStrip.Height);

    public RectangleF Pager => new(this.Left + 62f, this.Bottom - UiPager.Height, 140f, UiPager.Height);

    public RectangleF Detail => new(
        this.Left + ListWidth + UiMetrics.Space2, this.Top, InnerWidth - ListWidth - UiMetrics.Space2, this.Bottom - this.Top);

    /// <summary>Where the big envelope lies while no letter is read.</summary>
    public RectangleF Stage => new(this.Detail.X + UiMetrics.CardInset, this.Detail.Y + UiMetrics.CardInset, this.Detail.Width - (2f * UiMetrics.CardInset), 240f);

    public RectangleF StageLine => new(this.Stage.X, this.Stage.Bottom + UiMetrics.Space3, this.Stage.Width, 24f);

    public RectangleF Reply => new(this.Detail.Right - UiMetrics.CardInset - 92f, this.Detail.Y + UiMetrics.CardInset, 92f, 26f);

    public RectangleF Shelf => new(this.Detail.X, this.Detail.Bottom - ShelfHeight, this.Detail.Width, ShelfHeight);

    public RectangleF Body => new(
        this.Detail.X + UiMetrics.CardInset, this.Detail.Y + 62f, this.Detail.Width - (2f * UiMetrics.CardInset), this.Shelf.Y - this.Detail.Y - 66f);

    public RectangleF Claim => new(
        this.Detail.Right - UiMetrics.CardInset - ActionWidth, this.Detail.Bottom - UiMetrics.CardInset - ButtonHeight,
        ActionWidth, ButtonHeight);

    /// <summary>
    /// Not where <see cref="Claim"/> is: a second press on Claim, landing after the answer arrived, must not delete the letter.
    /// </summary>
    public RectangleF Delete => this.Claim with { X = this.Detail.X + UiMetrics.CardInset };

    public CellGrid Attachments => new(
        new Vector2(this.Detail.X + UiMetrics.CardInset, this.Detail.Bottom - UiMetrics.CardInset - ItemCell.Large),
        ItemCellSize.Large, MailLimits.MaxItems, MailLimits.MaxItems);

    public RectangleF LetterGold => new(this.Detail.X + UiMetrics.CardInset, this.Shelf.Y + UiMetrics.Space2, 200f, 20f);

    public BagPane Bag => new(new Vector2(this.Left, this.Top), ItemCellSize.Small);

    public RectangleF SendCard => new(this.Left, this.Bag.Card.Bottom + UiMetrics.Space2, BagWidth, this.Bottom - this.Bag.Card.Bottom - UiMetrics.Space2);

    public RectangleF AttachedCaption => new(
        this.SendCard.X + UiMetrics.CardInset, this.SendCard.Y + 10f, BagWidth - (2f * UiMetrics.CardInset), 18f);

    public CellGrid Attached => new(
        new Vector2(this.AttachedCaption.X, this.AttachedCaption.Bottom + 4f), ItemCellSize.Small, MailLimits.MaxItems, MailLimits.MaxItems);

    public RectangleF Gold
    {
        get
        {
            float x = this.Attached.Origin.X + this.Attached.Width + UiMetrics.Space3;
            return new RectangleF(x, this.Attached.Origin.Y + 4f, this.SendCard.Right - UiMetrics.CardInset - x, UiTextField.Height);
        }
    }

    public RectangleF Recipient => new(this.WriteLeft, this.Top + 18f, this.WriteWidth, UiTextField.Height);

    public RectangleF Message => new(this.WriteLeft, this.Recipient.Bottom + 26f, this.WriteWidth, 240f);

    public RectangleF Send => new(this.WriteLeft, this.Bottom - ButtonHeight, this.WriteWidth, ButtonHeight);

    /// <summary>The line above Send that says why it is off.</summary>
    public RectangleF SendReason => new(this.WriteLeft, this.Send.Y - 24f, this.WriteWidth, 20f);

    private float Left => this.Origin.X + UiMetrics.WindowInset;

    private float Top => this.Origin.Y + PageTop;

    private float Bottom => this.Origin.Y + Height - UiMetrics.WindowInset;

    private float WriteLeft => this.Left + BagWidth + UiMetrics.Space2;

    private float WriteWidth => InnerWidth - BagWidth - UiMetrics.Space2;

    public static MailLayout For(int viewportWidth, int viewportHeight) =>
        new(new Vector2(MathF.Floor((viewportWidth - Width) * 0.5f), MathF.Floor((viewportHeight - Height) * 0.5f)));

    /// <summary>Row <paramref name="row"/> of the letter list.</summary>
    public RectangleF Letter(int row) => new(this.Left, this.Top + (row * RowPitch), ListWidth, RowHeight);

    /// <summary>Postage (0) or what the wallet pays (1).</summary>
    public RectangleF Cost(int line) => new(this.AttachedCaption.X, this.Attached.Origin.Y + ItemCell.Small + 10f + (line * 20f), this.AttachedCaption.Width, 18f);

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
