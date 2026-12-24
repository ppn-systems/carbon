// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Collections.Generic;
using System.Numerics;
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

    internal SocialWindow(HudSurface surface, SocialModalWidget widget)
    {
        _surface = surface;
        _widget = widget;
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
                _widget.DrawTopOverlayGeometry(f.Geometry, f.ViewportWidth, f.ViewportHeight, f.Mouse, state.PointerDown);
                f.Geometry.End();

                f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
                _widget.DrawTopOverlayText(f.SpriteBatch, f.Fonts, f.ViewportWidth, f.ViewportHeight, f.Mouse, state.PointerDown);
                f.SpriteBatch.End();
            }
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => SocialModalLayout.TryHitTestClose(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => SocialModalLayout.ContainsPoint(mouse, width, height);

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
