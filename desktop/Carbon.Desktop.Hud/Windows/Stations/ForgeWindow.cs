// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Economy.Stations;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Economy.Vendor;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The blacksmith's forge anvil window (ADR-024, ADR-052, ADR-093).</summary>
public sealed class ForgeWindow : HudWindow
{
    /// <summary>How far from the forge the open window still stands.</summary>
    internal static float StayReach => StationScreens.ForgeStayReach;

    private readonly HudSurface _surface;
    private readonly ForgeAnvilModalWidget _widget;

    private readonly ToastFeedWidget _toasts;
    private readonly StationSwitch _switch;
    private readonly IWorldEconomyView _economy;
    private readonly IForgeSession _anvil;

    internal ForgeWindow(HudSurface surface, ToastFeedWidget toasts, StationSwitch stations,
        IWorldInventoryView inventory, IWorldEconomyView economy, IForgeSession anvil)
    {
        _economy = economy;
        _anvil = anvil;
        _switch = stations;
        _surface = surface;
        _toasts = toasts;
        _widget = new ForgeAnvilModalWidget(inventory, economy);
    }

    /// <summary>Gets or sets whether a screenshot preview holds the window open away from any forge.</summary>
    public bool IsPreview { get; set; }

    /// <summary>Closes the window, or opens it with a station in reach (the forge key).</summary>
    public void Toggle()
    {
        if (this.IsOpen)
        {
            this.Registry.Close(this);
            return;
        }

        _ = this.TryOpen();
    }

    internal override bool StaysOpen(IWorldSession session) =>
        this.IsPreview || _economy.IsNearForgeStation(StayReach);

    /// <summary>
    /// Opens the window in the place of any other (ADR-024), or says why not: it needs a forge station in reach, as the
    /// server's enhance command does.
    /// </summary>
    public bool TryOpen()
    {
        if (!_economy.IsNearForgeStation())
        {
            _toasts.Push(GameText.Get("forge.need_station"), NoticeTone.Warning);
            return false;
        }

        this.Registry.CloseAll();
        this.Registry.Open(this);
        return true;
    }

    /// <summary>Picks the piece with <paramref name="itemId"/> that the shown tab can work on, if any is carried.</summary>
    internal void Choose(uint itemId) => _widget.Choose(itemId);

    /// <summary>Gets the window's widget, for what the HUD asks of it outside a frame.</summary>
    internal ForgeAnvilModalWidget Widget => _widget;

    /// <summary>Gets the forge hammer animation (outcome VFX and sound cues, ADR-020).</summary>
    public ForgeEnhancementVfx Vfx => _widget.Vfx;

    /// <summary>Gets whether a press of the drill plays.</summary>
    internal bool IsDrilling => _widget.Sockets.Drill.IsActive;

    /// <summary>Raised on each sound beat of the gem tab's drill (ADR-197).</summary>
    public event Action<ForgeSfxCue> DrillCue
    {
        add => _widget.Sockets.Drill.Cue += value;
        remove => _widget.Sockets.Drill.Cue -= value;
    }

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
    public void BeginEnchantPending() => _widget.Enchanting.Sent();

    /// <summary>Picks a scroll choice on the Enchant tab (screenshot previews).</summary>
    public void PickEnchantScroll(int choice) => _widget.Enchanting.Pick(choice);

    /// <summary>Resolves the selected upgradable gear slot.</summary>
    public int ResolveTargetSlot() => _widget.ResolveTargetSlot();

    internal override int FocusPage => (int)_widget.Tab;

    internal void Step(float frameDt)
    {
        bool open = this.IsOpen;
        if (!open)
        {
            _widget.Forget();
        }

        _widget.Update(frameDt, open, _surface.Settings.Display.ReduceMotion);
    }

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);

        UiSettings settings = _surface.Settings;
        ForgeFrame forge = _widget.Frame(
            in f, _surface.State.PointerDown, settings.Display.ReduceFlashes, ForgeSheen.QualityFor(settings.Display, _surface.QualityInUse));
        StationOffer offer = StationScreens.Read(_economy, StationScreen.Enhance);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(f.ViewportWidth, f.ViewportHeight);
        RectangleF window = ForgeAnvilLayout.GetWindowRect(ox, oy);
        forge = forge with { HeaderRight = StationSwitchLayout.Left(in window, in offer) };
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(in forge);
        StationSwitch.DrawSkin(f.SpriteBatch, f.Skin, in window, in offer, StationScreen.Enhance, f.Mouse, _surface.State.PointerDown);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawGeometry(in forge);
        StationSwitch.DrawGlyphs(f.Geometry, in window, in offer, StationScreen.Enhance);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(in forge);
        f.SpriteBatch.End();

        _widget.DrawCard(in forge);
        _switch.DrawTip(in f, in window, in offer);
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
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(width, height);
        if (_switch.TryPress(mouse, ForgeAnvilLayout.GetWindowRect(ox, oy), StationScreen.Enhance, _economy))
        {
            return true;
        }

        if (this.HitCloseButton(mouse, width, height) || !this.Contains(mouse, width, height))
        {
            this.Registry.Close(this);
        }
        else if (_widget.Click(mouse, width, height) is { } request && request.TrySend(_anvil))
        {
            _widget.Sent();
        }

        return true;
    }

    internal override void HandleDrag(IWorldSession session, in HudWindowInput p) => _widget.Drag(p.Mouse, p.ViewportWidth, p.ViewportHeight);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        _widget.CollectFocus(targets, width, height);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(width, height);
        RectangleF window = ForgeAnvilLayout.GetWindowRect(ox, oy);
        StationSwitch.CollectFocus(targets, in window, StationScreens.Read(_economy, StationScreen.Enhance));
    }
}
