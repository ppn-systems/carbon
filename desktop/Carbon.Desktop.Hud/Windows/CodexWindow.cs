// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Elements;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The Codex &amp; Cosmetic Wardrobe window (ADR-079).</summary>
public sealed class CodexWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly CodexModalWidget _widget = new();

    internal CodexWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Codex;

    internal override int FocusPage => (int)_surface.State.Codex.ActiveTab;

    internal override void Render(in HudWindowFrame f)
    {
        // A held scroll bar follows the pointer while the button stays down.
        if (f.Mouse is { } held)
        {
            _widget.HandleDrag(held, _surface.State.PointerDown, _surface.State.Codex, f.ViewportWidth, f.ViewportHeight);
        }

        f.DrawScrim(138);
        _widget.Render(
            f.SpriteBatch, f.Geometry, f.Skin, f.Fonts, f.ScreenProj, f.World, f.Art, _surface.State.Codex, f.ViewportWidth, f.ViewportHeight,
            f.Mouse, f.AnimTime, _surface.State.PointerDown, f.Quality, f.ReduceMotion);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => CodexModalLayout.HitClose(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => CodexModalLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(in HudPointer p)
    {
        if (!_widget.HandleClick(p.Mouse, _surface.State.Codex, p.World, p.ViewportWidth, p.ViewportHeight))
        {
            _surface.State.ShowCodexModal = false;
            return false;
        }

        return true;
    }

    internal override bool HandleWheel(in HudPointer p, int notches)
    {
        _widget.HandleScroll(notches, p.Mouse, _surface.State.Codex, p.World, p.ViewportWidth, p.ViewportHeight);
        return true;
    }

    /// <summary>Closes every window and opens the Codex (ADR-079).</summary>
    public void Open()
    {
        _surface.State.CloseAllModals();
        _surface.State.Codex.ResetScrolls();
        _surface.State.ShowCodexModal = true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height) =>
        _widget.CollectFocus(targets, _surface.State.Codex, world, width, height);
}
