// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Settings.Pages;
using Carbon.Desktop.Ui.Menu.Widgets.Emblems;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Hud.Windows.Menus;

/// <summary>The System Settings &amp; Controls window.</summary>
public sealed class SettingsWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly SettingsModalWidget _widget;
    private readonly ModPackIconCache _modIcons;

    private readonly IRiftSession _rift;
    private readonly ITowerSession _tower;
    private readonly IWorldCombatView _combat;

    internal SettingsWindow(HudSurface surface, ModPackIconCache modIcons,
        IRiftSession rift, ITowerSession tower, IWorldCombatView combat)
    {
        _rift = rift;
        _tower = tower;
        _combat = combat;
        _surface = surface;
        _widget = new SettingsModalWidget(surface.Store);
        _widget.Account.Form = this.AccountForm;
        _modIcons = modIcons;
    }

    /// <summary>Gets the form of the Account page (ADR-127).</summary>
    public SettingsAccountForm AccountForm { get; } = new();

    /// <inheritdoc/>
    public override bool IsCapturingText => this.IsOpen && this.AccountForm.IsFocused;

    internal override bool StaysAbove => true;

    // The Account page's form, not one field, takes the typing (ADR-127).
    internal override bool TakesText => this.AccountForm.IsFocused;

    internal override void TypeChar(char ch) => this.AccountForm.AppendChar(ch);

    internal override void StepText(float dt) => this.AccountForm.Tick(dt);

    internal override void PressTextKey(EditingKeyPress press)
    {
        if (press.Key == EditingKey.Backspace)
        {
            this.AccountForm.Backspace();
        }
    }

    // No typed password outlives the settings, and none stays behind another window that covers them (ADR-127).
    internal override void OnClosed() => this.AccountForm.Clear();

    internal override void OnAnotherOpened() => this.AccountForm.Clear();

    /// <summary>Gets the window's widget, for what the HUD asks of it outside a frame.</summary>
    internal SettingsModalWidget Widget => _widget;

    // A question over the open page: of cheats on Options, of the door on the Game Menu.
    private bool IsAsking => _widget.Display.IsConfirmingCheats || _widget.Menu.IsAsking;

    internal override int FocusPage => ((int)_widget.CurrentPage << 1) | (this.IsAsking ? 1 : 0);

    internal override void Render(in HudWindowFrame f)
    {
        IGraphicsDevice device = _surface.Resources.Device;
        f.DrawScrim(160);
        _widget.Menu.CanLeaveRun = _rift.View.IsRunning || _tower.View.IsRunning;
        SettingsModalContext context = this.Context(_combat.IsLocalPlayerCreative);
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(f.SpriteBatch, f.Skin, f.ViewportWidth, f.ViewportHeight, f.Mouse, context, _modIcons, device);
        f.SpriteBatch.End();
        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawGeometry(f.Geometry, f.Font, f.ViewportWidth, f.ViewportHeight, f.Mouse, context, _modIcons, device);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(f.SpriteBatch, f.Font, f.ViewportWidth, f.ViewportHeight, context);
        f.SpriteBatch.End();
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height, _surface.State.IsOwnWorld);

    internal override bool TryGetDefaultConfirm(int width, int height, out Vector2 point)
    {
        point = default;
        if (!this.IsAsking)
        {
            return false;
        }

        RectangleF dialog = SettingsModalLayout.GetCheatsConfirmDialogRect(width, height);
        RectangleF accept = SettingsModalLayout.GetCheatsConfirmAcceptRect(in dialog);
        point = new Vector2(accept.X + (accept.Width * 0.5f), accept.Y + (accept.Height * 0.5f));
        return true;
    }

    // Steps back inside the pause and options pages; at the root the window closes.
    internal override bool HandleEscape(IWorldSession session) => _widget.HandleEscape();

    /// <summary>Gets whether the shown window has a Controls row waiting for a key.</summary>
    public bool IsCapturingKey => _surface.State.IsVisible && this.IsOpen && _widget.Controls.Capturing is not null;

    /// <summary>
    /// Gives this frame's input to a Controls row waiting for a key; while it returns <see langword="true"/> nothing else
    /// reads the frame.
    /// </summary>
    public bool PollKeyCapture(IInputState input, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(input);
        KeyboardSnapshot keyboard = input.Keyboard;
        MouseSnapshot mouse = input.Mouse;
        (Vector2 pointer, int width, int height) = _surface.ToCanvas(mouse.Position, windowWidth, windowHeight);
        return _surface.State.IsVisible && this.IsOpen &&
            _widget.Controls.Poll(in keyboard, in mouse, pointer, width, height, inWorld: true);
    }

    /// <summary>Gives this frame's keys, and the pointer on the scrollbars, to the shown Mods page.</summary>
    public SettingsModalAction UpdateModsPage(IInputState input, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!_surface.State.IsVisible || !this.IsOpen || windowWidth <= 0 || windowHeight <= 0)
        {
            return SettingsModalAction.None;
        }

        KeyboardSnapshot keyboard = input.Keyboard;
        MouseSnapshot mouse = input.Mouse;
        (Vector2 pointer, int width, int height) = _surface.ToCanvas(mouse.Position, windowWidth, windowHeight);
        return _widget.UpdateModsPage(
            in keyboard,
            pointer,
            mouse.IsButtonPressed(MouseButton.Left),
            mouse.IsButtonDown(MouseButton.Left),
            width,
            height,
            _surface.State.IsOwnWorld);
    }

    /// <summary>Routes scroll-wheel input inside the Settings modal when on a scrollable sub-page (ADR-071).</summary>
    public bool HandleSettingsScroll(int wheelDelta, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (!_surface.State.IsVisible || !this.IsOpen || wheelDelta == 0 || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _widget.HandleScroll(wheelDelta, mousePos, viewportWidth, viewportHeight, _surface.State.IsOwnWorld);
    }

    private SettingsModalContext Context(bool creative) => new(
        _surface.State.IsOwnWorld,
        _surface.State.LocalCheatsEnabled,
        _surface.State.LocalCheatsUsed,
        _surface.State.LocalCheatsNever,
        this.ShownGameMode(creative),
        InWorld: true,
        Window: _surface.Window,
        OpenLogFolder: _surface.OpenLogFolder,
        Lan: _surface.State.Lan,
        CopyText: _surface.CopyText);

    // A paused world shows its new mode only when it goes on; the menu says what was asked until then (ADR-199 D6).
    private Contracts.Common.Sidecar.GameMode ShownGameMode(bool creative) => _surface.State.AskedGameMode ??
        (creative ? Contracts.Common.Sidecar.GameMode.Creative : Contracts.Common.Sidecar.GameMode.Survival);

    /// <summary>Hit-tests clicks inside the System Settings &amp; Controls modal.</summary>
    public SettingsModalAction HandleSettingsClick(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && this.IsOpen && viewportWidth > 0 && viewportHeight > 0
            ? _widget.HandleClick(mousePos, viewportWidth, viewportHeight, this.Context(_surface.State.IsCreativeMode))
            : SettingsModalAction.None;
    }

    /// <summary>
    /// Follows the pointer with a held volume slider and writes it when the hold ends: the button let go, the page left, or
    /// the window closed, however it closed.
    /// </summary>
    public void HoldSlider(IInputState input, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!_widget.Audio.IsHolding)
        {
            return;
        }

        MouseSnapshot mouse = input.Mouse;
        (Vector2 pointer, int width, int height) = _surface.ToCanvas(mouse.Position, windowWidth, windowHeight);
        bool shown = _surface.State.IsVisible && this.IsOpen;
        _widget.Audio.Hold(pointer, shown && mouse.IsButtonDown(MouseButton.Left), width, height);
    }

    /// <summary>Writes a held slider, as when the world is left.</summary>
    public void ReleaseSlider() => _widget.Audio.Release();

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches) =>
        _widget.HandleScroll(notches, p.Mouse, p.ViewportWidth, p.ViewportHeight, _surface.State.IsOwnWorld);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        if (this.IsAsking)
        {
            RectangleF dialog = SettingsModalLayout.GetCheatsConfirmDialogRect(width, height);
            targets.Add(SettingsModalLayout.GetCheatsConfirmCancelRect(in dialog));
            targets.Add(SettingsModalLayout.GetCheatsConfirmAcceptRect(in dialog));
            return;
        }

        _widget.Menu.CanLeaveRun = _rift.View.IsRunning || _tower.View.IsRunning;
        _widget.CollectStops(targets, width, height, this.Context(_combat.IsLocalPlayerCreative));
    }
}
