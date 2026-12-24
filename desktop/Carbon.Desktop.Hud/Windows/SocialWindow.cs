// Copyright (c) 2026 PPN Systems. All rights reserved.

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

    internal SocialWindow(HudSurface surface, SocialModalWidget widget, PlayerTargetElement playerTarget)
    {
        _surface = surface;
        _widget = widget;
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
            _widget.DrawGeometry(f.Geometry, f.Fonts, f.ViewportWidth, f.ViewportHeight, state.Chat);
            f.Geometry.End();

            f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
            _widget.DrawText(f.SpriteBatch, f.Fonts, f.ViewportWidth, f.ViewportHeight, state.Chat, f.World.LocalPlayerGold);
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

    /// <summary>Handles a left click on the Social modal (ADR-060, ADR-066).</summary>
    public bool HandleSocialClick(
        ISocialSession social,
        Vector2 mouseWindowPos,
        int windowWidth,
        int windowHeight,
        IChatSession? chatSession = null,
        long localBalance = 0L)
    {
        ArgumentNullException.ThrowIfNull(social);
        if (_surface.State.IsSingleplayer || !_surface.State.IsVisible || _surface.State.CurrentModalKind != HudModalKind.Social)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = _surface.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _widget.HandleClick(social, _surface.State.Chat, mouse, width, height, chatSession, localBalance);
    }

    /// <summary>Scrolls the active list inside the Social modal (ADR-060, ADR-066).</summary>
    public bool HandleSocialScroll(int slotDelta, Vector2 mouseWindowPos, int windowWidth, int windowHeight)
    {
        if (_surface.State.IsSingleplayer || !_surface.State.IsVisible || _surface.State.CurrentModalKind != HudModalKind.Social)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = _surface.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _widget.HandleScroll(slotDelta, mouse, width, height, _surface.State.Chat);
    }

    /// <summary>Appends a typed character to whichever Social modal text field is focused.</summary>
    public bool AppendSocialChar(char ch) => _surface.State.Social.AppendChar(ch);

    /// <summary>Deletes one character from whichever Social modal text field is focused.</summary>
    public bool BackspaceSocialInput() => _surface.State.Social.Backspace();

    /// <summary>Cycles Tab between Create Guild name and tag fields.</summary>
    public bool CycleSocialInputs() => _surface.State.Social.CycleCreateInputs();

    /// <summary>Submits the active Social input form or confirms the open dialog on Enter.</summary>
    public bool HandleSocialEnter(ISocialSession social, long localBalance)
    {
        ArgumentNullException.ThrowIfNull(social);
        return _surface.State.Social.IsOpen && _widget.HandleEnterPressed(social, localBalance);
    }

    /// <summary>Handles Escape inside the Social modal (closes confirm dialog or blurs focused field first).</summary>
    public bool HandleSocialEscape() => _surface.State.Social.IsOpen && _widget.HandleEscapePressed();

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
