// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Elements.Bars;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Social.Guilds;

namespace Carbon.Desktop.Hud.Windows.Menus;

/// <summary>The Social hub window: friends, guild, directory, invites, blocked (ADR-060, ADR-066).</summary>
public sealed class SocialWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly SocialModalWidget _widget;
    private readonly PlayerTargetElement _playerTarget;

    private readonly ISocialSession _social;
    private readonly IChatSession _chat;
    private readonly IWorldEconomyView _economy;

    internal SocialWindow(HudSurface surface, PlayerTargetElement playerTarget,
        ISocialSession social, IChatSession chat, IWorldEconomyView economy)
    {
        _social = social;
        _chat = chat;
        _economy = economy;
        this.State = new SocialModalState(() => this.Registry.Close(this));
        _surface = surface;
        _widget = new SocialModalWidget(this.State);
        _playerTarget = playerTarget;
    }

    /// <summary>Gets the Social panel's state (ADR-060).</summary>
    public SocialModalState State { get; }

    /// <inheritdoc/>
    public override bool IsCapturingText => this.IsOpen && !_surface.State.IsAlone && this.State.IsCapturingText;

    /// <summary>Opens the window on <paramref name="tab"/>.</summary>
    public void Open(SocialTab tab)
    {
        this.Registry.Open(this);
        this.State.SelectTab(tab);
    }

    internal override void OnOpened() => this.State.OnOpened(this.State.ActiveTab);

    internal override void OnClosed() => this.State.OnClosed();

    internal override int FocusPage => ((int)this.State.ActiveTab << 1) | (this.State.HasConfirmDialog ? 1 : 0);

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (!state.IsAlone)
        {
            f.DrawScrim(138);

            f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
            _widget.DrawSkin(
                f.SpriteBatch, f.Skin, f.ViewportWidth, f.ViewportHeight, f.Mouse, state.Chat, _economy.LocalPlayerGold, state.PointerDown, f.ReduceMotion);
            f.SpriteBatch.End();

            f.Geometry.Begin(f.ScreenProj);
            _widget.DrawGeometry(f.Geometry, f.ViewportWidth, f.ViewportHeight, state.Chat);
            f.Geometry.End();

            f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
            _widget.DrawText(f.SpriteBatch, f.Skin, f.Fonts, f.ViewportWidth, f.ViewportHeight, state.Chat);
            f.SpriteBatch.End();

            UiConfirmDialog dialog = _widget.Dialog;
            if (dialog.IsVisible)
            {
                f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
                dialog.Draw(f.SpriteBatch, f.Skin, f.ViewportWidth, f.ViewportHeight, f.Mouse, state.PointerDown);
                f.SpriteBatch.End();

                f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
                dialog.DrawText(f.SpriteBatch, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight, f.Mouse, state.PointerDown);
                f.SpriteBatch.End();
            }
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => SocialModalLayout.TryHitTestClose(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => SocialModalLayout.ContainsPoint(mouse, width, height);

    /// <summary>
    /// Takes the latest friends and guild (ADR-060): the Social panel's rows and hover, the chat name menu's guild entry,
    /// the dimmed Guild chat tab and the usable icons of the player target frame.
    /// </summary>
    /// <param name="social">Friends and guilds.</param>
    /// <param name="selfName">The local character's name.</param>
    /// <param name="frameDt">Frame seconds.</param>
    /// <param name="chatSession">Optional chat session for accepting/declining offers or unblocking players.</param>
    /// <param name="localBalance">Local player's current gold balance for founding-cost checks.</param>
    public void Update(
        ISocialSession social,
        string selfName,
        float frameDt,
        IChatSession? chatSession = null,
        long localBalance = 0L)
    {
        ArgumentNullException.ThrowIfNull(social);
        _widget.Update(social, _surface.State.Chat, selfName, frameDt, chatSession, localBalance);

        SocialSnapshot snapshot = social.Snapshot;
        _surface.State.Chat.InGuild = snapshot.InGuild;
        _surface.State.Chat.CanInviteToGuild = GuildPermissions.CanInvite(snapshot.MyRank);
        _surface.State.CanAnswerGuildWar = GuildPermissions.CanAnswerWar(snapshot.MyRank);
        _playerTarget.UpdateActions(social);
    }

    internal override bool ServesSoloWorld => false;

    // The confirm question or the focused field goes first; the window closes itself after them (ADR-066).
    internal override bool TryEscapeBeforeDetails()
    {
        if (!_widget.HandleEscapePressed())
        {
            this.Registry.Close(this);
        }

        return true;
    }

    internal override TextFieldBuffer? TextField => this.State.FocusedInput;

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        if (p.Button != HudMouseButton.Left || _surface.State.IsAlone)
        {
            return false;
        }

        return _widget.HandleClick(_social, _surface.State.Chat, p.Mouse, p.ViewportWidth, p.ViewportHeight, _chat, _economy.LocalPlayerGold);
    }

    internal override void HandleDrag(IWorldSession session, in HudWindowInput p)
    {
        if (!_surface.State.IsAlone)
        {
            _widget.HandleDrag(_social, _surface.State.Chat, p.Mouse, p.ViewportWidth, p.ViewportHeight);
        }
    }

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches)
    {
        if (!_surface.State.IsAlone)
        {
            _ = _widget.HandleScroll(notches, p.Mouse, p.ViewportWidth, p.ViewportHeight, _surface.State.Chat);
        }

        return true;
    }

    internal override void HandleConfirm(IWorldSession session, in HudWindowInput p)
    {
        if (this.IsOpen)
        {
            _ = _widget.HandleEnterPressed(_social, _economy.LocalPlayerGold);
        }
    }

    internal override void CycleTextFields() => _ = this.State.CycleCreateInputs();

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        if (this.State.HasConfirmDialog)
        {
            UiDialogLayout dialog = _widget.Dialog.Layout(width, height);
            targets.Add(dialog.Cancel);
            targets.Add(dialog.Confirm);
            return;
        }

        // Social lays its rows out from the snapshot, so it hands over what it drew last frame.
        IReadOnlyList<RectangleF> drawn = _widget.Controls;
        for (int i = 0; i < drawn.Count; i++)
        {
            targets.Add(drawn[i]);
        }

        if (drawn.Count == 0)
        {
            RectangleF window = SocialModalLayout.WindowRect(width, height);
            targets.Add(SocialModalLayout.CloseRect(in window));
            for (int i = 0; i < SocialModalLayout.TabCount; i++)
            {
                targets.Add(SocialModalLayout.TabRect(in window, (SocialTab)i));
            }
        }
    }
}
