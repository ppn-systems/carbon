// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;

namespace Carbon.Desktop.Hud.Windows.Menus;

/// <summary>The Codex &amp; Cosmetic Wardrobe window (ADR-079).</summary>
public sealed class CodexWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly CodexModalWidget _widget;

    internal CodexWindow(HudSurface surface, IWorldCombatView combat, IWorldInventoryView inventory, ICodexSession codex, IAchievementSession achievements)
    {
        _surface = surface;
        _widget = new CodexModalWidget(combat, inventory, codex, achievements);
    }

    /// <summary>Gets the Codex and Cosmetic Wardrobe state (ADR-079).</summary>
    public CodexModalState State { get; } = new();

    internal override bool TakesPointerOnly => true;

    internal override int FocusPage => (int)this.State.ActiveTab;

    internal override void Render(in HudWindowFrame f)
    {
        // A held scroll bar follows the pointer while the button stays down.
        if (f.Mouse is { } held)
        {
            _widget.HandleDrag(held, _surface.State.PointerDown, this.State, f.ViewportWidth, f.ViewportHeight);
        }

        f.DrawScrim(138);
        _widget.Render(in f, this.State, _surface.State.PointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => CodexModalLayout.HitClose(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => CodexModalLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        if (!_widget.HandleClick(p.Mouse, this.State, p.ViewportWidth, p.ViewportHeight))
        {
            this.Registry.Close(this);
            return false;
        }

        return true;
    }

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches)
    {
        _widget.HandleScroll(notches, p.Mouse, this.State, p.ViewportWidth, p.ViewportHeight);
        return true;
    }

    /// <summary>Closes every window and opens the Codex (ADR-079).</summary>
    public void Open()
    {
        this.Registry.CloseAll();
        this.State.ResetScrolls();
        this.Registry.Open(this);
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height) =>
        _widget.CollectFocus(targets, this.State, width, height);
}
