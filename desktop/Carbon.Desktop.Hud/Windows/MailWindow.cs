// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Items.Catalog;
using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Mail;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The mail window (ADR-110).</summary>
public sealed class MailWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly MailTooltip _tooltip = new();
    private readonly MailModalWidget _widget = new();

    internal MailWindow(HudSurface surface) => _surface = surface;

    /// <summary>Gets the window's own state.</summary>
    public MailViewState View { get; } = new();

    /// <inheritdoc/>
    public override bool IsCapturingText => this.IsOpen && this.View.IsCapturingText;

    private MailContents? _view;

    /// <summary>Gets what the open window shows, or <see langword="null"/> while it is closed.</summary>
    public MailContents? Mail => this.IsOpen ? _view : null;

    /// <summary>Gets what the window draws: kept after it closed until its closing animation is over.</summary>
    public MailContents? Displayed => _view;

    /// <summary>Shows <paramref name="view"/> in the window, opening it, or closes it for <see langword="null"/>.</summary>
    public void Show(MailContents? view)
    {
        if (view is null)
        {
            this.Registry.Close(this);
            return;
        }

        _view = view;
        this.Registry.Open(this);
    }

    internal override void OnFadeEnded() => _view = null;

    internal override int FocusPage => (int)this.View.Tab;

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
        if (this.Mail is not { } contents)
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
