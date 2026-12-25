// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Items.Catalog;
using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Mail;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The mail window (ADR-110).</summary>
public sealed class MailWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly MailTooltip _tooltip = new();

    internal MailWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Mail;

    internal override int FocusPage => (int)_surface.State.MailView.Tab;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        f.DrawScrim(138);
        if (state.DisplayedMail is MailContents mail)
        {
            MailModalWidget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Fonts, f.Art, f.ScreenProj, f.World, mail, state.MailView, f.ViewportWidth, f.ViewportHeight, f.Mouse, state.PointerDown, f.AnimTime, f.Quality);
            _tooltip.Render(in f, mail, state.MailView, f.Mouse);
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        (float ox, float oy) = MailLayout.Origin(width, height);
        return MailLayout.CloseRect(ox, oy).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => MailLayout.Contains(mouse, width, height);

    internal override TextFieldBuffer? TextField
    {
        get
        {
            MailViewState view = _surface.State.MailView;
            return view.Recipient.IsFocused ? view.Recipient : view.Message.IsFocused ? view.Message : view.Gold;
        }
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        if (_surface.State.Mail is not { } contents)
        {
            return;
        }

        (float ox, float oy) = MailLayout.Origin(width, height);
        targets.Add(MailLayout.TabRect(ox, oy, 0));
        targets.Add(MailLayout.TabRect(ox, oy, 1));
        if (_surface.State.MailView.Tab == MailTab.Inbox)
        {
            for (int i = 0; i < contents.Letters.Count && i < MailLimits.PageSize; i++)
            {
                targets.Add(MailLayout.LetterRect(ox, oy, i));
            }

            if (MailLabels.Opened(contents, _surface.State.MailView) is { } opened)
            {
                if (opened.Sender.Length > 0)
                {
                    targets.Add(MailLayout.ReplyRect(ox, oy));
                }

                targets.Add(opened.HasContents ? MailLayout.ClaimRect(ox, oy) : MailLayout.DeleteRect(ox, oy));
            }

            targets.Add(MailLayout.PreviousRect(ox, oy));
            targets.Add(MailLayout.NextRect(ox, oy));
        }
        else
        {
            targets.Add(MailLayout.RecipientRect(ox, oy));
            targets.Add(MailLayout.MessageRect(ox, oy));
            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                targets.Add(MailLayout.BagRect(ox, oy, i));
            }

            for (int i = 0; i < MailLimits.MaxItems; i++)
            {
                targets.Add(MailLayout.AttachedRect(ox, oy, i));
            }

            targets.Add(MailLayout.GoldRect(ox, oy));
            targets.Add(MailLayout.SendRect(ox, oy));
        }

        targets.Add(MailLayout.CloseRect(ox, oy));
    }
}
