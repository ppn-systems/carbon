// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>Draws the mail window (ADR-110): the frame, the tabs and the page of the tab shown.</summary>
internal sealed class MailModalWidget
{
    private readonly IWorldInventoryView _inventory;

    internal MailModalWidget(IWorldInventoryView inventory)
    {
        _inventory = inventory;
        _letter = new MailLetterCard(inventory);
        _write = new MailWritePage(inventory);
    }

    private static readonly string[] s_tabKeys = ["mail.tab.inbox", "mail.tab.write"];

    private readonly UiTabStrip _tabs = new();
    private readonly MailInboxPage _inbox = new();
    private readonly MailLetterCard _letter;
    private readonly MailWritePage _write;
    private readonly ItemSlot[] _bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

    public void Render(in HudWindowFrame f, MailContents contents, MailViewState view, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentNullException.ThrowIfNull(view);
        MailLayout layout = MailLayout.For(f.ViewportWidth, f.ViewportHeight);
        _inventory.CopyInventorySlots(_bag);
        view.Labels.Refresh(contents, view, _inventory, f.Font, in layout);
        bool inbox = view.Tab == MailTab.Inbox;
        view.Moments.Follow(contents, f.AnimTime);
        MailEntry? opened = inbox ? MailLabels.Opened(contents, view) : null;
        MailEntry? page = opened is not null && !view.Moments.IsOpening(opened.Id) ? opened : null;
        if (inbox)
        {
            _letter.Read(in f, in layout, page, view.Moments);
        }
        else
        {
            _write.Read(in f, in layout, view, _bag);
        }

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, layout.Window, UiButton.Resolve(layout.Close, f.Mouse, pointerDown));
        _tabs.Draw(f.SpriteBatch, f.Skin, layout.Tabs, MailLayout.TabCount, (int)view.Tab, f.AnimTime, f.ReduceMotion);
        if (inbox)
        {
            _inbox.DrawSkin(in f, in layout, contents, view, pointerDown);
            UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.Detail);
            if (page is null)
            {
                MailWaitingPage.DrawSkin(in f, in layout);
            }
            else
            {
                _letter.DrawSkin(in f, in layout, page, pointerDown);
            }
        }
        else
        {
            _write.DrawSkin(in f, in layout, view, pointerDown);
        }

        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, layout.Window);
        if (inbox)
        {
            _inbox.DrawIcons(in f, in layout, contents);
            if (page is null)
            {
                MailWaitingPage.DrawEnvelope(
                    in f, in layout, view, opened is not null || view.Labels.Unread > 0, opened is { HasContents: true });
            }
            else
            {
                _letter.DrawIcons(in f, in layout);
            }
        }
        else
        {
            _write.DrawIcons(in f, in layout);
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.DrawTitle(
            f.SpriteBatch, f.Font, GameText.Get("mail.title"), layout.Window.X + UiMetrics.WindowInset + UiMetrics.Space1,
            layout.Window.Y, layout.Window.Width - 80f);
        for (int i = 0; i < MailLayout.TabCount; i++)
        {
            UiTabStrip.DrawText(f.SpriteBatch, f.Font, GameText.Get(s_tabKeys[i]), layout.Tabs, i, MailLayout.TabCount, (int)view.Tab == i);
        }

        if (inbox)
        {
            _inbox.DrawText(in f, in layout, contents, view);
            if (opened is null)
            {
                MailWaitingPage.DrawText(in f, in layout, view);
            }
            else if (page is not null)
            {
                _letter.DrawText(in f, in layout, view, page, pointerDown);
            }
        }
        else
        {
            _write.DrawText(in f, in layout, view, _bag, pointerDown);
        }

        f.SpriteBatch.End();
    }
}
