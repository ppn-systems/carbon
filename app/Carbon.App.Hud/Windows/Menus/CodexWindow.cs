// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Codex;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Windows.Menus;

/// <summary>The Codex &amp; Cosmetic Wardrobe window (ADR-079).</summary>
public sealed class CodexWindow : InGameWindow
{
    private readonly HudSurface _surface;
    private readonly CodexModalWidget _widget;

    internal CodexWindow(HudSurface surface, IWorldCombatView combat, IWorldInventoryView inventory, ICodexSession codex, IAchievementSession achievements,
        ExploredChunks explored, ICodexEffectIcons effectIcons)
    {
        _surface = surface;
        _widget = new CodexModalWidget(combat, inventory, codex, achievements, explored, effectIcons);
    }

    /// <summary>Gets the Codex and Cosmetic Wardrobe state (ADR-079).</summary>
    public CodexModalState State { get; } = new();

    internal override bool TakesPointerOnly => true;

    internal override int FocusPage => (int)this.State.ActiveTab;

    internal override void Render(in WindowFrame f)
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

    internal override bool HandlePointer(in WindowInput p)
    {
        if (!_widget.HandleClick(p.Mouse, this.State, p.ViewportWidth, p.ViewportHeight))
        {
            this.Registry.Close(this);
            return false;
        }

        return true;
    }

    internal override bool HandleWheel(in WindowInput p, int notches)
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

    internal bool TryFollowFocus(in RectangleF focused, bool backwards, int width, int height, out RectangleF next) =>
        _widget.TryFollowFocus(in focused, backwards, this.State, width, height, out next);

    internal override void CollectFocus(FocusTargets targets, int width, int height) =>
        _widget.CollectFocus(targets, this.State, width, height);
}
