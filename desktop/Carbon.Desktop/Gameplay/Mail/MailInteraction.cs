// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Mail;
using Carbon.Desktop.Input;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Gameplay.Mail;

/// <summary>
/// Scene-side controller of mail (ADR-110), like the auction's: asks for the unread count, mirrors what the server pushed
/// into the HUD, closes on another window or on walking away, and turns clicks and typing into requests.
/// </summary>
internal sealed partial class MailInteraction(IWorldSession session, HudOverlayRenderer hud, DesktopOptions? options = null, TimeProvider? time = null)
{
    private const float PollSeconds = 60f;

    // One tile more than the server serves, so the window does not close at its edge.
    private const int CloseSlackTiles = 1;

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly AskFirst<(string To, string Text, long Gold, int Attachments)> _ask = new();
    private float _untilPoll;
    private bool _shown;

    private MailViewState View => _hud.State.MailView;

    /// <summary>Once per frame: keeps the envelope current, shows what the server pushed, or closes.</summary>
    /// <param name="dt">Frame seconds.</param>
    public void Sync(float dt)
    {
        IMailSession mail = _session.Mail;
        _untilPoll -= dt;
        if (_untilPoll <= 0f && _session.IsReady)
        {
            _untilPoll = mail.TryPoll() ? PollSeconds : 1f;
        }

        _hud.State.MailUnread = mail.Unread;
        if (mail.TryTakeReply(out MailReply reply) && MailText.Reply(reply) is { } line)
        {
            _hud.PushNotification(line, reply.Result == MailResultCode.Ok ? NoticeTone.Info : NoticeTone.Warning);
            if (reply is { Request: MailRequestKind.Send, Result: MailResultCode.Ok })
            {
                this.View.ClearLetter();
            }
        }

        this.LetGoOfChangedAttachments();
        MailContents? active = mail.Active;
        if (active is not null &&
            ((_shown && _hud.State.Mail is null) ||
             _hud.State.ShowPlayerModal ||
             _hud.State.ShowForgeModal ||
             _hud.State.Trader is not null ||
             _hud.State.Repair.IsOpen ||
             _hud.State.Furnace is not null ||
             _hud.State.Chest is not null ||
             !this.IsNear()))
        {
            mail.Close();
            active = null;
        }

        if (active is not null && !_shown)
        {
            this.View.Reset();
        }
        else if (active is null && _shown)
        {
            // The boxes let go of the keyboard at once; the rest stays for the closing animation.
            this.View.Blur();
        }

        _hud.State.Mail = active;
        _shown = active is not null;
    }

    /// <summary>Types one character into the box that has the keyboard.</summary>
    /// <param name="ch">The character.</param>
    public void TypeChar(char ch)
    {
        bool typed = this.View.Recipient.AppendChar(ch) || this.View.Message.AppendChar(ch) ||
            (char.IsAsciiDigit(ch) && this.View.Gold.AppendChar(ch));
        if (typed)
        {
            this.Edited();
        }
    }

    /// <summary>Deletes one character from the box that has the keyboard.</summary>
    public void Backspace()
    {
        if (this.View.Recipient.Backspace() || this.View.Message.Backspace() || this.View.Gold.Backspace())
        {
            this.Edited();
        }
    }

    /// <summary>Handles the mouse and the wheel for the open window once per frame.</summary>
    /// <param name="input">This frame's input.</param>
    /// <param name="width">Viewport width.</param>
    /// <param name="height">Viewport height.</param>
    /// <param name="dt">Frame seconds, for the caret.</param>
    public void HandleWindowInput(in DesktopInputFrame input, int width, int height, float dt)
    {
        if (_hud.State.Mail is not { } contents)
        {
            return;
        }

        this.View.Recipient.Step(dt);
        this.View.Message.Step(dt);
        this.View.Gold.Step(dt);
        if (this.View.Tab == MailTab.Inbox && input.ScrollSlotDelta != 0)
        {
            this.Turn(contents, Math.Sign(input.ScrollSlotDelta));
        }

        if (!input.LeftClickPressed)
        {
            return;
        }

        Vector2 mouse = input.MouseScreenPosition;
        MailTarget target = MailLayout.HitTest(mouse, width, height, this.View.Tab, out int index);
        if (target == MailTarget.Close || !MailLayout.Contains(mouse, width, height))
        {
            _hud.State.Mail = null;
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
                    _ = _session.Mail.TryRead(this.View.Selected);
                }

                break;
            case MailTarget.Claim when opened is { HasContents: true }:
                _ = _session.Mail.TryClaim(opened.Id);
                break;
            case MailTarget.Delete when opened is { HasContents: false }:
                _ = _session.Mail.TryDelete(opened.Id);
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
            case MailTarget.BagSlot when !BagSlots.Read(_session, index).IsEmpty:
                this.View.Toggle(index, BagSlots.Read(_session, index));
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

        if (!_ask.Press(this.Asked(), _time.GetElapsedTime(0).TotalSeconds))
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
            ItemSlot item = slot < 0 ? ItemSlot.Empty : BagSlots.Read(_session, slot);
            attachments.Add((slot, item.ItemId, item.Quantity));
        }

        return (this.View.Recipient.Text.Trim(), this.View.Message.Text, this.TypedGold(), attachments.ToHashCode());
    }

    private long TypedGold() => long.TryParse(this.View.Gold.Text, NumberStyles.None, CultureInfo.InvariantCulture, out long typed) ? typed : 0L;

    // The server checks everything.
    private void Post()
    {
        Span<ushort> slots = stackalloc ushort[MailLimits.MaxItems];
        Span<ushort> ids = stackalloc ushort[MailLimits.MaxItems];
        Span<int> quantities = stackalloc int[MailLimits.MaxItems];
        int count = 0;
        for (int i = 0; i < this.View.Attached.Length; i++)
        {
            int slot = this.View.Attached[i];
            ItemSlot item = slot < 0 ? ItemSlot.Empty : BagSlots.Read(_session, slot);
            if (!item.IsEmpty)
            {
                (slots[count], ids[count], quantities[count]) = ((ushort)slot, (ushort)item.ItemId, item.Quantity);
                count++;
            }
        }

        _ = _session.Mail.TrySend(new MailDraft(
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
            _ = _session.Mail.TryPage(page);
        }
    }

    // An attached place lets go when its slot holds something else: the letter must not send an item never chosen.
    private void LetGoOfChangedAttachments()
    {
        if (this.View.HasAttachments)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            _session.CopyInventorySlots(bag);
            this.View.LetGo(bag[..PlayerInventoryLayout.BagLimit]);
        }
    }

    private bool IsNear() => StationReach.IsNearStructure(
        _session.ChunkWorld.Buildings, _session.LocalPlayerInterpolatedPosition, _session.ChunkWorld.TileSize,
        StructureKind.Mailbox, StructureKind.Mailbox, InteractionReach.Of(StructureKind.Mailbox).Widened(CloseSlackTiles).WholeTiles);
}
