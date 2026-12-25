// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Abstractions.Session;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Social;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The Social hub window: friends, guild, directory, invites, blocked (ADR-060, ADR-066).</summary>
public sealed class SocialWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly SocialModalWidget _widget;
    private readonly PlayerTargetElement _playerTarget;

    internal SocialWindow(HudSurface surface, PlayerTargetElement playerTarget)
    {
        _surface = surface;
        _widget = new SocialModalWidget(surface.State.Social);
        _playerTarget = playerTarget;
    }

    internal override HudModalKind Kind => HudModalKind.Social;

    internal override int FocusPage => ((int)_surface.State.Social.ActiveTab << 1) | (_surface.State.Social.HasConfirmDialog ? 1 : 0);

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (!state.IsSingleplayer)
        {
            f.DrawScrim(138);

            f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
            _widget.DrawSkin(f.SpriteBatch, f.Skin, f.ViewportWidth, f.ViewportHeight, f.Mouse, state.Chat, f.World.LocalPlayerGold, state.PointerDown);
            f.SpriteBatch.End();

            f.Geometry.Begin(f.ScreenProj);
            _widget.DrawGeometry(f.Geometry, f.ViewportWidth, f.ViewportHeight, state.Chat);
            f.Geometry.End();

            f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
            _widget.DrawText(f.SpriteBatch, f.Skin, f.Fonts, f.ViewportWidth, f.ViewportHeight, state.Chat, f.World.LocalPlayerGold);
            f.SpriteBatch.End();

            if (state.Social.HasConfirmDialog)
            {
                f.Geometry.Begin(f.ScreenProj);
                _widget.DrawTopOverlayGeometry(f.Geometry, f.ViewportWidth, f.ViewportHeight, f.Mouse, state.PointerDown, f.Skin.SoftShadows);
                f.Geometry.End();

                f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
                _widget.DrawTopOverlayText(f.SpriteBatch, f.Fonts, f.ViewportWidth, f.ViewportHeight, f.Mouse, state.PointerDown);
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
    /// <param name="mouseWindowPos">Mouse in window pixels, if any.</param>
    /// <param name="windowWidth">Window width.</param>
    /// <param name="windowHeight">Window height.</param>
    /// <param name="chatSession">Optional chat session for accepting/declining offers or unblocking players.</param>
    /// <param name="localBalance">Local player's current gold balance for founding-cost checks.</param>
    public void Update(
        ISocialSession social,
        string selfName,
        float frameDt,
        Vector2? mouseWindowPos,
        int windowWidth,
        int windowHeight,
        IChatSession? chatSession = null,
        long localBalance = 0L)
    {
        ArgumentNullException.ThrowIfNull(social);
        (Vector2 mouse, _, _) = _surface.ToCanvas(mouseWindowPos ?? Vector2.Zero, windowWidth, windowHeight);
        bool mouseOverModal = mouseWindowPos is not null && _surface.State.IsVisible && _surface.State.CurrentModalKind == HudModalKind.Social;
        _widget.Update(social, selfName, frameDt, mouseOverModal ? mouse : null, chatSession, localBalance);

        SocialSnapshot snapshot = social.Snapshot;
        _surface.State.Chat.InGuild = snapshot.InGuild;
        _surface.State.Chat.CanInviteToGuild = snapshot.MyRank >= GuildRank.Officer;
        _playerTarget.UpdateActions(social);
    }

    /// <summary>Handles Escape inside the Social modal (closes confirm dialog or blurs focused field first).</summary>
    public bool HandleSocialEscape() => _surface.State.Social.IsOpen && _widget.HandleEscapePressed();

    internal override TextFieldBuffer? TextField => _surface.State.Social.FocusedInput;

    internal override bool HandlePointer(in HudPointer p)
    {
        if (p.Button != HudMouseButton.Left || _surface.State.IsSingleplayer)
        {
            return false;
        }

        return _widget.HandleClick(p.Social, _surface.State.Chat, p.Mouse, p.ViewportWidth, p.ViewportHeight, p.Chat, p.World.LocalPlayerGold);
    }

    internal override bool HandleWheel(in HudPointer p, int notches)
    {
        if (!_surface.State.IsSingleplayer)
        {
            _ = _widget.HandleScroll(notches, p.Mouse, p.ViewportWidth, p.ViewportHeight, _surface.State.Chat);
        }

        return true;
    }

    internal override void HandleConfirm(in HudPointer p)
    {
        if (_surface.State.Social.IsOpen)
        {
            _ = _widget.HandleEnterPressed(p.Social, p.World.LocalPlayerGold);
        }
    }

    internal override void CycleTextFields() => _ = _surface.State.Social.CycleCreateInputs();

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        if (_surface.State.Social.HasConfirmDialog)
        {
            SocialConfirmDialog.ComputeRects(width, height, out _, out _, out RectangleF confirm, out RectangleF cancel);
            targets.Add(cancel);
            targets.Add(confirm);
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
            float scale = SocialModalLayout.Scale(width, height);
            targets.Add(SocialModalLayout.CloseRect(window, scale));
            for (int i = 0; i < 4; i++)
            {
                targets.Add(SocialModalLayout.TabRect(window, scale, i));
            }
        }
    }
}
