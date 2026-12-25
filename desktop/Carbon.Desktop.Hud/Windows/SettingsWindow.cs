// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Menu.Widgets;
using System;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Silk.NET.Input;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Settings;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The System Settings &amp; Controls window.</summary>
public sealed class SettingsWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly SettingsModalWidget _widget;
    private readonly ModPackIconCache _modIcons;

    internal SettingsWindow(HudSurface surface, ModPackIconCache modIcons)
    {
        _surface = surface;
        _widget = new SettingsModalWidget { AccountForm = surface.State.AccountForm };
        _modIcons = modIcons;
    }

    /// <summary>Gets the window's widget, for what the HUD asks of it outside a frame.</summary>
    internal SettingsModalWidget Widget => _widget;

    internal override HudModalKind Kind => HudModalKind.Settings;

    internal override int FocusPage => ((int)_widget.CurrentPage << 1) | (_widget.IsConfirmingLocalCheats ? 1 : 0);

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        IGraphicsDevice device = _surface.Resources.Device;
        f.DrawScrim(160);
        _widget.CanLeaveRun = f.World.Rift.IsRunning || f.World.Tower.IsRunning;
        SettingsModalContext context = new(
            state.IsSingleplayer,
            state.LocalCheatsEnabled,
            state.LocalCheatsUsed,
            f.World.IsLocalPlayerCreative ? Contracts.Common.GameMode.Creative : Contracts.Common.GameMode.Survival,
            InWorld: true,
            Window: _surface.Window);
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(f.SpriteBatch, f.Skin, _surface.Settings, f.ViewportWidth, f.ViewportHeight, f.Mouse, context, _modIcons, device);
        f.SpriteBatch.End();
        if (_widget.CurrentPage is SettingsPage.Mods or SettingsPage.Account)
        {
            f.Geometry.Begin(f.ScreenProj);
            _widget.DrawGeometry(f.Geometry, f.Font, f.ViewportWidth, f.ViewportHeight, f.Mouse, context, _modIcons, device);
            f.Geometry.End();
        }

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(f.SpriteBatch, f.Font, _surface.Settings, f.ViewportWidth, f.ViewportHeight, context);
        f.SpriteBatch.End();
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height, _surface.State.IsSingleplayer);

    internal override bool TryGetDefaultConfirm(int width, int height, out Vector2 point)
    {
        point = default;
        if (!_widget.IsConfirmingLocalCheats)
        {
            return false;
        }

        RectangleF dialog = SettingsModalLayout.GetCheatsConfirmDialogRect(width, height);
        RectangleF accept = SettingsModalLayout.GetCheatsConfirmAcceptRect(in dialog);
        point = new Vector2(accept.X + (accept.Width * 0.5f), accept.Y + (accept.Height * 0.5f));
        return true;
    }

    /// <summary>Steps back inside the Pause/Options hierarchy on Escape; returns false when the root menu should close.</summary>
    public bool HandleSettingsEscape() => _widget.HandleEscape();

    /// <summary>Gets whether the shown window has a Controls row waiting for a key.</summary>
    public bool IsCapturingKey => _surface.State.IsVisible && _surface.State.ShowSettingsModal && _widget.IsCapturingKey;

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
        return _surface.State.IsVisible && _surface.State.ShowSettingsModal &&
            _widget.PollKeyCapture(in keyboard, in mouse, _surface.Settings, pointer, width, height, inWorld: true);
    }

    /// <summary>Gives this frame's keys, and the pointer on the scrollbars, to the shown Mods page.</summary>
    public SettingsModalAction UpdateModsPage(IInputState input, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!_surface.State.IsVisible || !_surface.State.ShowSettingsModal || windowWidth <= 0 || windowHeight <= 0)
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
            _surface.State.IsSingleplayer);
    }

    /// <summary>Routes scroll-wheel input inside the Settings modal when on a scrollable sub-page (ADR-071).</summary>
    public bool HandleSettingsScroll(int wheelDelta, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (!_surface.State.IsVisible || !_surface.State.ShowSettingsModal || wheelDelta == 0 || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _widget.HandleScroll(wheelDelta, mousePos, viewportWidth, viewportHeight, _surface.State.IsSingleplayer);
    }

    /// <summary>Hit-tests clicks inside the System Settings &amp; Controls modal.</summary>
    public SettingsModalAction HandleSettingsClick(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        SettingsModalAction action = _surface.State.IsVisible && _surface.State.ShowSettingsModal && viewportWidth > 0 && viewportHeight > 0
            ? _widget.HandleClick(
                mousePos,
                _surface.Settings,
                viewportWidth,
                viewportHeight,
                new SettingsModalContext(
                    _surface.State.IsSingleplayer,
                    _surface.State.LocalCheatsEnabled,
                    _surface.State.LocalCheatsUsed,
                    _surface.State.IsCreativeMode ? Contracts.Common.GameMode.Creative : Contracts.Common.GameMode.Survival,
                    InWorld: true,
                    Window: _surface.Window))
            : SettingsModalAction.None;
        _surface.Resources.UiScale.Choice = _surface.Settings.UiScaleChoice; // a new UI scale applies at once, in the world and back in the menus
        return action;
    }

    internal override bool HandleWheel(in HudPointer p, int notches) =>
        _widget.HandleScroll(notches, p.Mouse, p.ViewportWidth, p.ViewportHeight, _surface.State.IsSingleplayer);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        bool solo = _surface.State.IsSingleplayer;
        SettingsPage page = _widget.CurrentPage;
        if (_widget.IsConfirmingLocalCheats)
        {
            RectangleF dialog = SettingsModalLayout.GetCheatsConfirmDialogRect(width, height);
            targets.Add(SettingsModalLayout.GetCheatsConfirmCancelRect(in dialog));
            targets.Add(SettingsModalLayout.GetCheatsConfirmAcceptRect(in dialog));
            return;
        }

        _widget.CanLeaveRun = world.Rift.IsRunning || world.Tower.IsRunning;
        (float ox, float oy, float panelW, _) = SettingsModalLayout.Frame(page, width, height, solo);
        switch (page)
        {
            case SettingsPage.Menu:
                targets.Add(SettingsModalLayout.GetMenuBackToGameRect(ox, oy));
                targets.Add(SettingsModalLayout.GetMenuOptionsRect(ox, oy));
                targets.Add(SettingsModalLayout.GetMenuAudioRect(ox, oy));
                targets.Add(SettingsModalLayout.GetMenuControlsRect(ox, oy));
                targets.Add(SettingsModalLayout.GetMenuLanguageRect(ox, oy));
                targets.Add(SettingsModalLayout.GetMenuModsRect(ox, oy, _widget.CanLeaveRun));
                if (_widget.CanLeaveRun)
                {
                    targets.Add(SettingsModalLayout.GetMenuLeaveRunRect(ox, oy));
                }

                targets.Add(SettingsModalLayout.GetMenuReturnToTitleRect(ox, oy));
                if (!solo)
                {
                    targets.Add(SettingsModalLayout.GetMenuAccountRect(ox, oy));
                    targets.Add(SettingsModalLayout.GetMenuSignOutRect(ox, oy));
                }

                break;
            case SettingsPage.Options:
                for (int i = 0; i < SettingsOptionsPage.OptionCount; i++)
                {
                    targets.Add(SettingsModalLayout.GetDisplayOptionRect(ox, oy, i));
                }

                if (solo)
                {
                    targets.Add(SettingsModalLayout.GetLocalCheatsButtonRect(ox, oy));
                    targets.Add(SettingsModalLayout.GetLocalGameModeButtonRect(ox, oy));
                }

                break;
            case SettingsPage.Audio:
                // The sliders take their value from where they are clicked, so Enter has no value to give them.
                for (int i = SettingsAudioPage.AudioSliderCount; i < SettingsAudioPage.AudioOptionCount; i++)
                {
                    targets.Add(SettingsModalLayout.GetOptionButtonRect(ox, oy, i / 2, i % 2));
                }

                break;
            case SettingsPage.Mods:
                return; // the page moves its own focus: see UpdateModsPage
            case SettingsPage.Account:
                for (int i = 0; i < SettingsAccountForm.StopCount; i++)
                {
                    targets.Add(SettingsAccountForm.StopRect(ox, oy, i));
                }

                break;
            case SettingsPage.Controls:
                for (int i = 0; i < KeyBindings.ActionCount; i++)
                {
                    targets.Add(SettingsModalLayout.GetControlRowRect(ox, oy, (GameAction)i));
                }

                targets.Add(SettingsModalLayout.GetControlsResetRect(ox, oy));
                break;
            default:
                break;
        }

        if (page != SettingsPage.Menu)
        {
            targets.Add(SettingsModalLayout.GetDoneButtonRect(ox, oy, panelW, page, solo));
        }

        targets.Add(_widget.CloseRect(width, height, solo));
    }
}
