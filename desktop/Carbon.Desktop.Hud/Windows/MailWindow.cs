// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Items.Catalog;
using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Mail;
using Carbon.Desktop.Ui.Skin;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Hud.Windows;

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

    internal MailWindow(HudSurface surface, ToastFeedWidget toasts, TimeProvider time)
    {
        _surface = surface;
        _toasts = toasts;
        _clicks = new MailClicks(this, time);
    }

    /// <summary>Gets the window's own state.</summary>
    public MailViewState View { get; } = new();

    /// <inheritdoc/>
    public override bool IsCapturingText => this.IsOpen && this.View.IsCapturingText;

    internal override int FocusPage => (int)this.View.Tab;

    /// <summary>Sends the letter as written.</summary>
    internal void Post(IWorldSession session)
    {
        _clicks.Follow(session);
        _clicks.Post();
    }

    // Keeps the envelope current and says what the server answered, whether the window is open or not.
    internal override void Follow(IWorldSession session, float dt)
    {
        _clicks.Follow(session);
        IMailSession mail = session.Mail;
        _untilPoll -= dt;
        if (_untilPoll <= 0f && session.IsReady)
        {
            _untilPoll = mail.TryPoll() ? PollSeconds : 1f;
        }

        _surface.State.MailUnread = mail.Unread;
        if (mail.TryTakeReply(out MailReply reply) && MailText.Reply(reply) is { } line)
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
            session.CopyInventorySlots(bag);
            this.View.LetGo(bag[..PlayerInventoryLayout.BagLimit]);
        }
    }

    internal override MailContents? Active(IWorldSession session) => session.Mail.Active;

    internal override void Dismiss(IWorldSession session) => session.Mail.Close();

    internal override bool IsInReach(IWorldSession session, MailContents view) => StationReach.IsNearStructure(
        session.ChunkWorld.Buildings, session.LocalPlayerInterpolatedPosition, session.ChunkWorld.TileSize,
        StructureKind.Mailbox, StructureKind.Mailbox, InteractionReach.Of(StructureKind.Mailbox).Widened(CloseSlackTiles).WholeTiles);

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
            _clicks.Follow(session);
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
            for (int i = 0; i < contents.Letters.Count && i < MailLimits.PageSize; i++)
            {
                targets.Add(layout.Letter(i));
            }

            if (MailLabels.Opened(contents, this.View) is { } opened)
            {
                if (opened.Sender.Length > 0)
                {
                    targets.Add(layout.Reply);
                }

                targets.Add(MailLetterCard.Action(in layout, opened));
            }

            targets.Add(UiPager.PreviousRect(layout.Pager));
            targets.Add(UiPager.NextRect(layout.Pager));
        }
        else
        {
            targets.Add(layout.Recipient);
            targets.Add(layout.Message);
            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                targets.Add(layout.Bag.SlotRect(i));
            }

            for (int i = 0; i < MailLimits.MaxItems; i++)
            {
                targets.Add(layout.Attached.SlotRect(i));
            }

            targets.Add(layout.Gold);
            targets.Add(layout.Send);
        }

        targets.Add(layout.Close);
    }
}
