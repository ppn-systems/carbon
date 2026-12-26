// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Windows;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>The mouse and the typing in the mail window (ADR-110): clicks and typed words become requests.</summary>
/// <param name="window">The mail window.</param>
/// <param name="time">The clock the "Send?" question is asked by.</param>
internal sealed class MailClicks(MailWindow window, TimeProvider time)
{
    private readonly AskFirst<(string To, string Text, long Gold, int Attachments)> _ask = new();
    private IWorldSession? _session;

    private MailViewState View => window.View;

    private IWorldSession Session => _session ?? throw new InvalidOperationException("The mail window has not followed a session.");

    /// <summary>
    /// Takes the session the requests go to, and listens to the typed boxes once: any edit of the letter takes back the armed
    /// "Send?" question.
    /// </summary>
    public void Follow(IWorldSession session)
    {
        if (_session is null)
        {
            this.View.Recipient.Typed += this.Edited;
            this.View.Message.Typed += this.Edited;
            this.View.Gold.Typed += this.Edited;
        }

        _session = session;
    }

    /// <summary>Handles the pointer and the wheel over the open window, once a frame.</summary>
    public void Handle(MailContents contents, in HudWindowInput input)
    {
        if (this.View.Tab == MailTab.Inbox && input.Wheel != 0)
        {
            this.Turn(contents, Math.Sign(input.Wheel));
        }

        if (!input.LeftPressed)
        {
            return;
        }

        MailLayout layout = MailLayout.For(input.ViewportWidth, input.ViewportHeight);
        MailTarget target = layout.HitTest(input.Mouse, this.View.Tab, out int index);
        if (target == MailTarget.Close || !layout.Window.Contains(input.Mouse))
        {
            window.Show(null);
            return;
        }

        this.Press(contents, target, index);
    }

    private void Press(MailContents contents, MailTarget target, int index)
    {
        bool confirming = this.View.ConfirmSend;
        this.View.ConfirmSend = false;
        this.View.Recipient.IsFocused = target == MailTarget.Recipient;
        this.View.Message.IsFocused = target == MailTarget.Message;
        this.View.Gold.IsFocused = target == MailTarget.Gold;
        MailEntry? opened = MailLabels.Opened(contents, this.View);

        switch (target)
        {
            case MailTarget.Tab:
                this.View.Tab = (MailTab)index;
                break;
            case MailTarget.Letter when index < contents.Letters.Count:
                this.View.Selected = contents.Letters[index].Id;
                if (!contents.Letters[index].Read)
                {
                    _ = this.Session.Mail.TryRead(this.View.Selected);
                }

                break;
            case MailTarget.Claim when opened is { HasContents: true }:
                _ = this.Session.Mail.TryClaim(opened.Id);
                break;
            case MailTarget.Delete when opened is { HasContents: false }:
                _ = this.Session.Mail.TryDelete(opened.Id);
                break;
            case MailTarget.Reply when opened is { Sender.Length: > 0 }:
                this.View.Tab = MailTab.Write;
                // A letter begun for somebody else must not go to the sender, goods or text.
                string draftFor = this.View.Recipient.Text.Trim();
                if (draftFor.Length > 0 && !string.Equals(draftFor, opened.Sender, StringComparison.OrdinalIgnoreCase))
                {
                    this.View.ClearLetter();
                }

                this.View.Recipient.SetText(opened.Sender);
                this.View.Message.IsFocused = true;
                break;
            case MailTarget.Previous:
                this.Turn(contents, -1);
                break;
            case MailTarget.Next:
                this.Turn(contents, 1);
                break;
            case MailTarget.BagSlot when !BagSlots.Read(this.Session, index).IsEmpty:
                this.View.Toggle(index, BagSlots.Read(this.Session, index));
                break;
            case MailTarget.Attached:
                this.View.Detach(index);
                break;
            case MailTarget.Send:
                this.Send(confirming);
                break;
            case MailTarget.None:
            case MailTarget.Close:
            case MailTarget.Letter:
            case MailTarget.Claim:
            case MailTarget.Delete:
            case MailTarget.Recipient:
            case MailTarget.Message:
            case MailTarget.Gold:
            case MailTarget.BagSlot:
            case MailTarget.Reply:
            default:
                break;
        }

        this.View.Touch();
    }

    // The window shows the postage; only the second click sends the letter that was asked about.
    private void Send(bool standing)
    {
        if (this.View.Recipient.Text.Trim().Length == 0)
        {
            this.View.Recipient.IsFocused = true;
            return;
        }

        if (!standing)
        {
            _ask.Reset();
        }

        if (!_ask.Press(this.Asked(), time.GetElapsedTime(0).TotalSeconds))
        {
            this.View.ConfirmSend = true;
            return;
        }

        this.Post();
    }

    private (string To, string Text, long Gold, int Attachments) Asked()
    {
        HashCode attachments = default;
        foreach (int slot in this.View.Attached)
        {
            ItemSlot item = slot < 0 ? ItemSlot.Empty : BagSlots.Read(this.Session, slot);
            attachments.Add((slot, item.ItemId, item.Quantity));
        }

        return (this.View.Recipient.Text.Trim(), this.View.Message.Text, this.TypedGold(), attachments.ToHashCode());
    }

    private long TypedGold() => long.TryParse(this.View.Gold.Text, NumberStyles.None, CultureInfo.InvariantCulture, out long typed) ? typed : 0L;

    /// <summary>Sends the letter as written; the server checks everything.</summary>
    public void Post()
    {
        Span<ushort> slots = stackalloc ushort[MailLimits.MaxItems];
        Span<ushort> ids = stackalloc ushort[MailLimits.MaxItems];
        Span<int> quantities = stackalloc int[MailLimits.MaxItems];
        int count = 0;
        for (int i = 0; i < this.View.Attached.Length; i++)
        {
            int slot = this.View.Attached[i];
            ItemSlot item = slot < 0 ? ItemSlot.Empty : BagSlots.Read(this.Session, slot);
            if (!item.IsEmpty)
            {
                (slots[count], ids[count], quantities[count]) = ((ushort)slot, (ushort)item.ItemId, item.Quantity);
                count++;
            }
        }

        _ = this.Session.Mail.TrySend(new MailDraft(
            this.View.Recipient.Text.Trim(), this.View.Message.Text, this.TypedGold(), slots[..count].ToArray(), ids[..count].ToArray(), quantities[..count].ToArray()));
    }

    private void Edited()
    {
        this.View.ConfirmSend = false;
        this.View.Touch();
    }

    private void Turn(MailContents contents, int step)
    {
        int last = Math.Max(0, (contents.Total - 1) / MailLimits.PageSize);
        int page = Math.Clamp(contents.Page + step, 0, last);
        if (page != contents.Page)
        {
            _ = this.Session.Mail.TryPage(page);
        }
    }
}
