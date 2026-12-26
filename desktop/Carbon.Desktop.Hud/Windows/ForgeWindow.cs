// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Hud;
using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Rendering.Effects.Forge;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The blacksmith's forge anvil window (ADR-024, ADR-052, ADR-093).</summary>
public sealed class ForgeWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly ForgeAnvilModalWidget _widget;

    private readonly ToastFeedWidget _toasts;

    internal ForgeWindow(HudSurface surface, ToastFeedWidget toasts)
    {
        _surface = surface;
        _toasts = toasts;
        _widget = new ForgeAnvilModalWidget();
    }

    /// <summary>Gets or sets whether a screenshot preview holds the window open away from any forge.</summary>
    public bool IsPreview { get; set; }

    /// <summary>Closes the window, or opens it with a station in reach (the forge key).</summary>
    public void Toggle(IWorldSession session)
    {
        if (this.IsOpen)
        {
            this.Registry.Close(this);
            return;
        }

        _ = this.TryOpen(session);
    }

    internal override bool StaysOpen(IWorldSession session) =>
        this.IsPreview || session.IsNearForgeStation(StationReach.NpcPx + StationNpcReach.SlackPx);

    /// <summary>
    /// Opens the window in the place of any other (ADR-024), or says why not: it needs a forge station in reach, as the
    /// server's enhance command does.
    /// </summary>
    public bool TryOpen(IWorldSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsNearForgeStation())
        {
            _toasts.Push(GameText.Get("forge.need_station"), NoticeTone.Warning);
            return false;
        }

        this.Registry.CloseAll();
        this.Registry.Open(this);
        return true;
    }

    /// <summary>Gets the window's widget, for what the HUD asks of it outside a frame.</summary>
    internal ForgeAnvilModalWidget Widget => _widget;

    /// <summary>Gets the forge hammer animation (outcome VFX and sound cues, ADR-020).</summary>
    public ForgeEnhancementVfx Vfx => _widget.Vfx;

    /// <summary>Gets or sets a value indicating whether the window shows its gem sockets tab (ADR-093).</summary>
    public bool SocketMode
    {
        get => _widget.SocketMode;
        set => _widget.SocketMode = value;
    }

    /// <summary>Gets or sets a value indicating whether the window shows its Enchant tab (ADR-052).</summary>
    public bool EnchantMode
    {
        get => _widget.EnchantMode;
        set => _widget.EnchantMode = value;
    }

    /// <summary>Starts the Enchant tab's weaving effect after a request was sent.</summary>
    public void BeginEnchantPending() => _widget.Enchanting.BeginPending();

    /// <summary>Picks a scroll choice on the Enchant tab (screenshot previews).</summary>
    public void PickEnchantScroll(int choice) => _widget.Enchanting.Pick(choice);

    /// <summary>Resolves the selected upgradable gear slot.</summary>
    public int ResolveTargetSlot(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return _widget.ResolveTargetSlot(world);
    }

    internal override int FocusPage => (int)_widget.Tab;

    internal void Step(float frameDt, IWorldReadModel world)
    {
        bool open = this.IsOpen;
        if (!open)
        {
            _widget.Forget();
        }

        _widget.Update(frameDt, world, open);
    }

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);

        UiSettings settings = _surface.Settings;
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(f.SpriteBatch, f.Skin, f.World, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown, f.AnimTime, f.ReduceMotion, settings.Display.ReduceFlashes);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawGeometry(
            f.Geometry, f.World, f.Art, f.ViewportWidth, f.ViewportHeight,
            new StageStyle(f.Quality, f.ReduceMotion, settings.Display.ReduceFlashes), f.AnimTime, ForgeSheen.QualityFor(settings.Display, _surface.QualityInUse));
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(f.SpriteBatch, f.Skin, f.Fonts, f.World, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown, f.ReduceMotion);
        f.SpriteBatch.End();

        _widget.DrawCard(in f);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => _widget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches)
    {
        _widget.Scroll(notches);
        return true;
    }

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        if (p.Button != HudMouseButton.Left)
        {
            return false;
        }

        _widget.BeginPress();
        Vector2 mouse = p.Mouse;
        int width = p.ViewportWidth;
        int height = p.ViewportHeight;
        if (this.HitCloseButton(mouse, width, height) || !this.Contains(mouse, width, height))
        {
            this.Registry.Close(this);
        }
        else if (_widget.TryHandleEnchantClick(mouse, session, width, height, out EnchantRequest enchant))
        {
            // The rune circle spins while the server rolls the line (ADR-052); the result effect plays when it arrives.
            if (enchant.IsValid && session.Forge.TryEnchant(enchant.SlotIndex, enchant.Action, enchant.ScrollItemId, enchant.LineIndex))
            {
                _widget.Enchanting.BeginPending();
            }
        }
        else if (_widget.TryHandleSocketClick(mouse, session, width, height, out SocketRequest socket))
        {
            if (socket.IsValid)
            {
                _ = session.Forge.TrySocket(socket.Action, socket.SlotIndex, socket.SocketIndex, socket.GemSlotIndex);
            }
        }
        else if (_widget.TryHitTestForgeButton(mouse, width, height))
        {
            int target = _widget.ResolveTargetSlot(session);
            if (target >= 0 && !_widget.Vfx.IsActive && _widget.TryResolveProtection(session, out ushort scroll) &&
                session.Forge.TryUpgrade((ushort)target, scroll))
            {
                // The hammer charges while the server rolls; the outcome effect plays when its result arrives.
                _widget.Vfx.BeginCharge();
            }
        }
        else
        {
            _ = _widget.TrySelectGearAt(mouse, session, width, height);
        }

        return true;
    }

    internal override void HandleDrag(IWorldSession session, in HudWindowInput p) => _widget.Drag(p.Mouse, p.ViewportWidth, p.ViewportHeight);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height) =>
        _widget.CollectFocus(targets, world, width, height);
}
