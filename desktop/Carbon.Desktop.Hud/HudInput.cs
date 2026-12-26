// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Windows;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Hud;

/// <summary>
/// The HUD's pointer and keyboard entry that no single window owns: which open window a point or a key belongs to. Each
/// window's own hit-tests, clicks, scrolls and text input are on its class in <c>Windows/</c>, and each element's in
/// <c>Elements/</c> (window pixels in, mapped onto the canvas).
/// </summary>
/// <remarks>
/// Keyboard focus lives inside the top window (<c>docs/art/hud-ui.md</c>, "Keyboard"): Tab walks the window's controls and
/// Enter presses the focused one through the same click handlers the mouse uses. The rectangles are the ones the windows
/// draw and hit-test, collected only when a key asks for them.
/// </remarks>
public sealed class HudInput
{
    private readonly HudSurface _surface;
    private readonly HudWindowRegistry _windows;
    private readonly WorldMapWindow _worldMap;
    private readonly CodexWindow _codex;
    private readonly PetsWindow _pets;
    private readonly StatusEffectsElement _statusEffects;
    private readonly HudFocusTargets _focusTargets = new();
    private int _focusIndex = -1;
    private int _focusLayer;
    private RectangleF _focusRect;
    private Vector2? _pointerAtFocus;
    private bool _pointerTookOver;

    private const float PointerTakesOverAt = 4f;

    internal HudInput(HudSurface surface, HudWindowRegistry windows, WorldMapWindow worldMap, CodexWindow codex, PetsWindow pets, StatusEffectsElement statusEffects)
    {
        _surface = surface;
        _windows = windows;
        _worldMap = worldMap;
        _codex = codex;
        _pets = pets;
        _statusEffects = statusEffects;
    }

    /// <summary>Gets the focused control in canvas units, or <see langword="null"/> when nothing has focus.</summary>
    internal RectangleF? FocusedRect => _focusIndex >= 0 && _focusLayer == this.FocusLayer() ? _focusRect : null;

    /// <summary>Drops the keyboard focus (a click or a scroll moved what was under it).</summary>
    public void ClearFocus() => _focusIndex = -1;

    /// <summary>Moves the focus to the next control of the top window, or the previous one; wraps at both ends.</summary>
    public void MoveFocus(IWorldSession world, bool backwards, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        int layer = this.FocusLayer();
        if (layer != _focusLayer)
        {
            _focusLayer = layer;
            _focusIndex = -1;
        }

        int count = this.CollectFocusTargets(world, windowWidth, windowHeight);
        if (count == 0)
        {
            _focusIndex = -1;
            return;
        }

        _focusIndex = _focusIndex < 0
            ? (backwards ? count - 1 : 0)
            : (_focusIndex + (backwards ? count - 1 : 1)) % count;
        _focusRect = _focusTargets[_focusIndex];
        _pointerAtFocus = null;
        _pointerTookOver = false;
    }

    /// <summary>Whether the focus is on a slider, which Enter does not press.</summary>
    internal bool IsFocusOnSlider => this.FocusedRect is not null && _focusTargets.IsSlider(_focusIndex);

    /// <summary>Gives an editing key to the focused control; only a slider takes one.</summary>
    internal void PressFocused(EditingKey key)
    {
        if (this.FocusedRect is not null)
        {
            _focusTargets.TakeKey(_focusIndex, key);
        }
    }

    /// <summary>
    /// Gets where a window takes the pointer to be, in canvas units: on the focused control, so hover looks and item cards
    /// follow the keyboard, until the pointer itself has moved. A carried stack always follows the pointer itself.
    /// </summary>
    internal Vector2? WindowPointer(Vector2? mouse)
    {
        if (this.FocusedRect is not { } focused || _surface.State.IsCarryingStack)
        {
            return mouse;
        }

        _pointerAtFocus ??= mouse;
        _pointerTookOver |= mouse is { } now && _pointerAtFocus is { } then &&
            Vector2.DistanceSquared(now, then) > PointerTakesOverAt * PointerTakesOverAt;
        return _pointerTookOver ? mouse : new Vector2(focused.X + (focused.Width * 0.5f), focused.Y + (focused.Height * 0.5f));
    }

    /// <summary>
    /// Drops the focus when another layer is on top or the control under the ring is no longer the one focused, so Enter
    /// never presses what the ring is not on.
    /// </summary>
    public void ValidateFocus(IWorldSession world, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (_focusIndex >= 0 &&
            (_focusLayer != this.FocusLayer() ||
             _focusIndex >= this.CollectFocusTargets(world, windowWidth, windowHeight) ||
             !_focusTargets[_focusIndex].Equals(_focusRect)))
        {
            _focusIndex = -1;
        }
    }

    /// <summary>Returns the window-pixel centre of the focused control, where Enter clicks.</summary>
    public bool TryGetFocusPoint(IWorldSession world, int windowWidth, int windowHeight, out Vector2 point)
    {
        ArgumentNullException.ThrowIfNull(world);
        point = default;
        this.ValidateFocus(world, windowWidth, windowHeight);
        if (_focusIndex < 0)
        {
            return false;
        }

        point = _surface.Resources.UiScale.ToWindow(new Vector2(
            _focusRect.X + (_focusRect.Width * 0.5f),
            _focusRect.Y + (_focusRect.Height * 0.5f)));
        return true;
    }

    /// <summary>
    /// Returns where Enter clicks in a dialog that has no focus and whose confirm button is not a click already routed to
    /// Enter (see <c>HudWindow.TryGetDefaultConfirm</c>). Dialogs that destroy or spend have no default.
    /// </summary>
    public bool TryGetDefaultConfirmPoint(int windowWidth, int windowHeight, out Vector2 point)
    {
        point = default;
        if (_windows.Current is not HudWindow window)
        {
            return false;
        }

        (_, int width, int height) = _surface.ToCanvas(Vector2.Zero, windowWidth, windowHeight);
        if (!window.TryGetDefaultConfirm(width, height, out Vector2 canvas))
        {
            return false;
        }

        point = _surface.Resources.UiScale.ToWindow(canvas);
        return true;
    }

    // Changes whenever another window, tab, page or dialog is on top, so focus never carries over to it.
    private int FocusLayer()
    {
        HudWindow? window = _windows.Current;
        return window is null ? 0 : (window.Ordinal << 8) | window.FocusPage;
    }

    /// <summary>Fills the focus list for the top window (or the death screen) and returns how many controls it holds.</summary>
    private int CollectFocusTargets(IWorldSession world, int windowWidth, int windowHeight)
    {
        _focusTargets.Clear();
        (_, int width, int height) = _surface.ToCanvas(Vector2.Zero, windowWidth, windowHeight);
        if (!_surface.State.IsVisible || width <= 0 || height <= 0)
        {
            return 0;
        }

        if (world.Death.View is not null)
        {
            // No button takes the focus before the window stands: Enter would answer what is not shown.
            if (_surface.Death.IsWindowStanding)
            {
                DeathScreenElement.CollectFocus(_focusTargets, world, width, height);
            }
        }
        else
        {
            _windows.Current?.CollectFocus(_focusTargets, world, width, height);
        }

        return _focusTargets.Count;
    }

    /// <summary>Returns whether <paramref name="mousePos"/> hits the close button of whichever modal is open.</summary>
    public bool TryHitTestModalCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_surface.State.IsVisible || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        HudWindow? window = _windows.Current;
        return window is not null && window.HitCloseButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Returns whether <paramref name="mousePos"/> falls inside the currently open modal window (including top tabs).</summary>
    public bool IsPointInActiveModal(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_surface.State.IsVisible || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        HudWindow? window = _windows.Current;
        return window is not null && window.Contains(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>
    /// Offers this frame's click to the open window if the pointer is all it takes. Returns
    /// whether such a window is open: the world gets no input then, clicked or not.
    /// </summary>
    public bool RouteWindowClick(
        IWorldReadModel world,
        IGameplayController controller,
        ITraderSession trading,
        ISocialSession social,
        Vector2 mousePos,
        bool leftClickPressed,
        int viewportWidth,
        int viewportHeight,
        bool shiftHeld = false)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(trading);
        ArgumentNullException.ThrowIfNull(social);
        HudWindow? window = _windows.Current;
        if (window is not { TakesPointerOnly: true })
        {
            return false;
        }

        if (leftClickPressed && _surface.State.IsVisible && viewportWidth > 0 && viewportHeight > 0)
        {
            (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
            HudPointer pointer = new(world, controller, trading, social, mousePos, viewportWidth, viewportHeight, shiftHeld);
            _ = window.HandlePointer(in pointer);
        }

        return true;
    }

    /// <summary>Gets the field typed letters go to: the focused one of the window on top, or <see langword="null"/>.</summary>
    public TextFieldBuffer? TextField => this.Top?.TextField is { IsFocused: true } focused ? focused : null;

    /// <summary>Moves to the next field of the window on top, while one is typed in.</summary>
    public void CycleTextFields() => this.Top?.CycleTextFields();

    /// <summary>Gives a frame's pointer, in window pixels, to the window on top.</summary>
    internal void DeliverInput(IWorldSession session, in HudWindowInput input)
    {
        if (this.Top is not { } window || input.ViewportWidth <= 0 || input.ViewportHeight <= 0)
        {
            return;
        }

        (Vector2 mouse, int width, int height) = _surface.ToCanvas(input.Mouse, input.ViewportWidth, input.ViewportHeight);
        HudWindowInput canvas = input with { Mouse = mouse, ViewportWidth = width, ViewportHeight = height };
        window.HandleInput(session, in canvas);
    }

    /// <summary>Gives a click to the window on top, whichever button it is.</summary>
    internal bool DeliverClick(in HudPointer pointer) =>
        this.Top is { } window && this.TryToCanvas(in pointer, out HudPointer canvas) && window.HandlePointer(in canvas);

    /// <summary>Gives a wheel turn to the window on top; returns whether it used it.</summary>
    internal bool DeliverWheel(in HudPointer pointer, int notches) =>
        this.Top is { } window && this.TryToCanvas(in pointer, out HudPointer canvas) && window.HandleWheel(in canvas, notches);

    /// <summary>Gives the held pointer to the window on top.</summary>
    internal void DeliverDrag(in HudPointer pointer)
    {
        if (this.Top is { } window && this.TryToCanvas(in pointer, out HudPointer canvas))
        {
            window.HandleDrag(in canvas);
        }
    }

    /// <summary>Gives Enter to the window on top.</summary>
    internal void DeliverConfirm(in HudPointer pointer)
    {
        if (this.Top is { } window && this.TryToCanvas(in pointer, out HudPointer canvas))
        {
            window.HandleConfirm(in canvas);
        }
    }

    private HudWindow? Top => _surface.State.IsVisible ? _windows.Current : null;

    private bool TryToCanvas(in HudPointer pointer, out HudPointer canvas)
    {
        (Vector2 mouse, int width, int height) = _surface.ToCanvas(pointer.Mouse, pointer.ViewportWidth, pointer.ViewportHeight);
        canvas = pointer with { Mouse = mouse, ViewportWidth = width, ViewportHeight = height };
        return pointer.ViewportWidth > 0 && pointer.ViewportHeight > 0;
    }

    /// <summary>Opens the world map (the minimap click and screenshot previews).</summary>
    public void OpenWorldMapModal(IWorldReadModel world) => _worldMap.OpenWorldMapModal(world);

    /// <summary>Opens the Codex window locally (ADR-079).</summary>
    public void OpenCodexModal() => _codex.Open();

    /// <summary>Opens the pet window (ADR-104).</summary>
    public void OpenPetModal(IWorldReadModel world) => _pets.Open(world);

    /// <summary>Gets whether the status effect details panel is open.</summary>
    public bool IsStatusEffectDetailsOpen => _statusEffects.IsStatusEffectDetailsOpen;
}
