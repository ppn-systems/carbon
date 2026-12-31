// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Items.Containers;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Hud.Windows.Menus;

/// <summary>The mail window (ADR-110).</summary>
public sealed class MailWindow : HudServerWindow<MailContents>
{
    private readonly HudSurface _surface;
    private readonly MailTooltip _tooltip = new();
    private readonly MailModalWidget _widget = new();

    private const float PollSeconds = 60f;

    // One tile more than the server serves, so the window does not close at its edge.
    private const int CloseSlackTiles = 1;

    private readonly ToastFeedWidget _toasts;
    private readonly MailClicks _clicks;
    private float _untilPoll;

    private readonly IMailSession _mail;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldTerrainView _terrain;

    internal MailWindow(HudSurface surface, ToastFeedWidget toasts, TimeProvider time,
        IMailSession mail, IWorldInventoryView inventory, IWorldTerrainView terrain)
    {
        _mail = mail;
        _inventory = inventory;
        _terrain = terrain;
        _surface = surface;
        _toasts = toasts;
        _clicks = new MailClicks(this, time, mail, inventory);
        _clicks.Listen();
    }

    /// <summary>Gets the window's own state.</summary>
    public MailViewState View { get; } = new();

    /// <inheritdoc/>
    public override bool IsCapturingText => this.IsOpen && this.View.IsCapturingText;

    internal override int FocusPage => (int)this.View.Tab;

    // Keeps the envelope current and says what the server answered, whether the window is open or not.
    internal override void Follow(IWorldSession session, float dt)
    {
        _untilPoll -= dt;
        if (_untilPoll <= 0f && _terrain.IsReady)
        {
            _untilPoll = _mail.TryPoll() ? PollSeconds : 1f;
        }

        _surface.State.MailUnread = _mail.Unread;
        if (_mail.TryTakeReply(out MailReply reply) && MailText.Reply(reply) is { } line)
        {
            _toasts.Push(line, reply.Result == MailResultCode.Ok ? NoticeTone.Info : NoticeTone.Warning);
            if (reply is { Request: MailRequestKind.Send, Result: MailResultCode.Ok })
            {
                this.View.ClearLetter();
            }
        }

        // An attached place lets go when its slot holds something else: the letter must not send an item never chosen.
        if (this.View.HasAttachments)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            _inventory.CopyInventorySlots(bag);
            this.View.LetGo(bag[..PlayerInventoryLayout.BagLimit]);
        }
    }

    internal override MailContents? Active(IWorldSession session) => _mail.Active;

    internal override void Dismiss(IWorldSession session) => _mail.Close();

    internal override bool IsInReach(IWorldSession session, MailContents view) => _terrain.ChunkWorld.Hand.TryFindPiece(
        _terrain.LocalPlayerInterpolatedPosition, StructureKind.Mailbox, StructureKind.Mailbox,
        new ThingReach(InteractionReach.Of(StructureKind.Mailbox).Widened(CloseSlackTiles).WholeTiles, ReachMeasure.TileSquare), out _, out _);

    internal override void Showing(MailContents? next, bool wasShown)
    {
        if (next is not null && !wasShown)
        {
            this.View.Reset();
        }
        else if (next is null && wasShown)
        {
            // The boxes let go of the keyboard at once; the rest stays for the closing animation.
            this.View.Blur();
        }
    }

    internal override void HandleInput(IWorldSession session, in HudWindowInput input)
    {
        if (this.Content is { } contents)
        {
            _clicks.Handle(contents, in input);
        }
    }

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        f.DrawScrim(UiPalette.Scrim.A);
        if (this.Displayed is MailContents mail)
        {
            _widget.Render(in f, mail, this.View, state.PointerDown);
            _tooltip.Render(in f, mail, this.View);
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => MailLayout.For(width, height).Close.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => MailLayout.For(width, height).Window.Contains(mouse);

    internal override TextFieldBuffer? TextField
    {
        get
        {
            MailViewState view = this.View;
            return view.Recipient.IsFocused ? view.Recipient : view.Message.IsFocused ? view.Message : view.Gold;
        }
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        if (this.Content is not { } contents)
        {
            return;
        }

        MailLayout layout = MailLayout.For(width, height);
        for (int i = 0; i < MailLayout.TabCount; i++)
        {
            targets.Add(UiTabStrip.TabRect(layout.Tabs, i, MailLayout.TabCount));
        }

        if (this.View.Tab == MailTab.Inbox)
        {
            this.CollectInbox(targets, contents, in layout);
        }
        else
        {
            this.CollectLetter(targets, _inventory, in layout);
        }

        targets.Add(layout.Close);
    }

    // Only what is drawn and can be pressed: no button while a seal breaks, no pager for one page.
    private void CollectInbox(HudFocusTargets targets, MailContents contents, in MailLayout layout)
    {
        for (int i = 0; i < contents.Letters.Count && i < MailLimits.PageSize; i++)
        {
            targets.Add(layout.Letter(i));
        }

        if (MailLabels.Opened(contents, this.View) is { } opened && !this.View.Moments.IsOpening(opened.Id))
        {
            if (opened.Sender.Length > 0)
            {
                targets.Add(layout.Reply);
            }

            if (opened.HasContents || !this.View.Moments.IsTaking(opened.Id))
            {
                targets.Add(MailLetterCard.Action(in layout, opened));
            }
        }

        if (MailInboxPage.Pages(contents) > 1)
        {
            if (contents.Page > 0)
            {
                targets.Add(UiPager.PreviousRect(layout.Pager));
            }

            if (contents.Page < MailInboxPage.Pages(contents) - 1)
            {
                targets.Add(UiPager.NextRect(layout.Pager));
            }
        }
    }

    // No empty place of the bag or the parcel, and no Send without a recipient.
    private void CollectLetter(HudFocusTargets targets, IWorldInventoryView world, in MailLayout layout)
    {
        targets.Add(layout.Recipient);
        targets.Add(layout.Message);
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(bag);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!bag[i].IsEmpty && !bag[i].IsPerishable)
            {
                targets.Add(layout.Bag.SlotRect(i));
            }
        }

        for (int i = 0; i < MailLimits.MaxItems; i++)
        {
            if (this.View.Attached[i] >= 0)
            {
                targets.Add(layout.Attached.SlotRect(i));
            }
        }

        targets.Add(layout.Gold);
        if (MailWritePage.HasRecipient(this.View))
        {
            targets.Add(layout.Send);
        }
    }
}
