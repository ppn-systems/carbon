// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Elements.Bars;
using Carbon.App.Hud.Windows.Menus;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.App.Hud.Composition;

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
public sealed class InputRouting
{
    private readonly HudSurface _surface;
    private readonly WindowRegistry _windows;
    private readonly WorldMapWindow _worldMap;
    private readonly CodexWindow _codex;
    private readonly PetsWindow _pets;
    private readonly StatusEffectsElement _statusEffects;
    private readonly DeathScreenElement _deathScreen;
    private readonly FocusTargets _focusTargets = new();
    private int _focusIndex = -1;
    private int _focusLayer;
    private RectangleF _focusRect;
    private bool _focusFixed;
    private Vector2? _pointerAtFocus;
    private bool _pointerTookOver;

    private const float PointerTakesOverAt = 4f;

    internal InputRouting(HudSurface surface, WindowRegistry windows, WorldMapWindow worldMap, CodexWindow codex, PetsWindow pets, StatusEffectsElement statusEffects, DeathScreenElement deathScreen)
    {
        _surface = surface;
        _windows = windows;
        _worldMap = worldMap;
        _codex = codex;
        _pets = pets;
        _statusEffects = statusEffects;
        _deathScreen = deathScreen;
    }

    /// <summary>Gets the focused control in canvas units, or <see langword="null"/> when nothing has focus.</summary>
    internal RectangleF? FocusedRect => _focusIndex >= 0 && _focusLayer == this.FocusLayer() ? _focusRect : null;

    /// <summary>Drops the keyboard focus (a click or a scroll moved what was under it).</summary>
    public void ClearFocus() => _focusIndex = -1;

    /// <summary>Moves the focus to the next control of the top window, or the previous one; wraps at both ends.</summary>
    public void MoveFocus(IDeathSession death, bool backwards, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(death);
        int layer = this.FocusLayer();
        if (layer != _focusLayer)
        {
            _focusLayer = layer;
            _focusIndex = -1;
        }

        if (this.FollowCodexWall(death, backwards, windowWidth, windowHeight))
        {
            return;
        }

        int count = this.CollectFocusTargets(death, windowWidth, windowHeight);
        if (count == 0)
        {
            _focusIndex = -1;
            return;
        }

        _focusIndex = _focusIndex < 0
            ? (backwards ? count - 1 : 0)
            : (_focusIndex + (backwards ? count - 1 : 1)) % count;
        _focusRect = _focusTargets[_focusIndex];
        _focusFixed = _focusTargets.IsFixed(_focusIndex);
        _pointerAtFocus = null;
        _pointerTookOver = false;
    }

    // A wall of the codex holds more rows than show: the focus takes the wall along instead of leaving it.
    private bool FollowCodexWall(IDeathSession death, bool backwards, int windowWidth, int windowHeight)
    {
        if (_focusIndex < 0 || death.View is not null || !ReferenceEquals(_windows.Current, _codex))
        {
            return false;
        }

        (_, int width, int height) = _surface.ToCanvas(Vector2.Zero, windowWidth, windowHeight);
        if (!_codex.TryFollowFocus(in _focusRect, backwards, width, height, out RectangleF next))
        {
            return false;
        }

        int count = this.CollectFocusTargets(death, windowWidth, windowHeight);
        for (int i = 0; i < count; i++)
        {
            if (_focusTargets[i].Equals(next))
            {
                _focusIndex = i;
                _focusRect = next;
                _focusFixed = false;
                _pointerAtFocus = null;
                _pointerTookOver = false;
                return true;
            }
        }

        return false;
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
    /// never presses what the ring is not on. A fixed button keeps it when only its place in the list changed.
    /// </summary>
    public void ValidateFocus(IDeathSession death, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(death);
        if (_focusIndex < 0)
        {
            return;
        }

        if (_focusLayer != this.FocusLayer())
        {
            _focusIndex = -1;
            return;
        }

        int count = this.CollectFocusTargets(death, windowWidth, windowHeight);
        _focusIndex = this.Find(_focusRect, _focusIndex, count);
    }

    // Where the focused control stands now, -1 when it is gone. A list's cell at another index may hold another thing.
    private int Find(RectangleF rect, int was, int count)
    {
        if (was < count && _focusTargets[was].Equals(rect))
        {
            return was;
        }

        for (int i = 0; _focusFixed && i < count; i++)
        {
            if (_focusTargets.IsFixed(i) && _focusTargets[i].Equals(rect))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Returns the window-pixel centre of the focused control, where Enter clicks.</summary>
    public bool TryGetFocusPoint(IDeathSession death, int windowWidth, int windowHeight, out Vector2 point)
    {
        ArgumentNullException.ThrowIfNull(death);
        point = default;
        this.ValidateFocus(death, windowWidth, windowHeight);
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
    /// Enter (see <c>InGameWindow.TryGetDefaultConfirm</c>). Dialogs that destroy or spend have no default.
    /// </summary>
    public bool TryGetDefaultConfirmPoint(int windowWidth, int windowHeight, out Vector2 point)
    {
        point = default;
        if (_windows.Current is not InGameWindow window)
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
        InGameWindow? window = _windows.Current;
        return window is null ? 0 : (window.Ordinal << 8) | window.FocusPage;
    }

    /// <summary>Fills the focus list for the top window (or the death screen) and returns how many controls it holds.</summary>
    private int CollectFocusTargets(IDeathSession death, int windowWidth, int windowHeight)
    {
        _focusTargets.Clear();
        (_, int width, int height) = _surface.ToCanvas(Vector2.Zero, windowWidth, windowHeight);
        if (!_surface.State.IsVisible || width <= 0 || height <= 0)
        {
            return 0;
        }

        if (death.View is not null)
        {
            // No button takes the focus before the window stands: Enter would answer what is not shown.
            if (_surface.Death.IsWindowStanding)
            {
                _deathScreen.CollectFocus(_focusTargets, death, width, height);
            }
        }
        else
        {
            _windows.Current?.CollectFocus(_focusTargets, width, height);
        }

        return _focusTargets.Count;
    }

    /// <summary>Returns whether <paramref name="mousePos"/> falls inside the currently open modal window (including top tabs).</summary>
    public bool IsPointInActiveModal(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_surface.State.IsVisible || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        InGameWindow? window = _windows.Current;
        return window is not null && window.Contains(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>
    /// Gives a frame's input, its pointer in window pixels, to the window on top. Returns <see langword="false"/> when none
    /// takes it, so the input is the world's: no window, a hidden HUD, or a server's window in a solo world.
    /// </summary>
    internal bool DeliverInput(in WindowInput input)
    {
        if (this.Top is not { } window || (!window.ServesSoloWorld && _surface.State.IsAlone))
        {
            return false;
        }

        if (this.TryToCanvas(in input, out WindowInput canvas))
        {
            window.HandleInput(in canvas);
        }

        return true;
    }

    /// <summary>Gives a wheel turn to the window on top; returns whether it used it.</summary>
    internal bool DeliverWheel(in WindowInput input, int notches) =>
        this.Top is { } window && this.TryToCanvas(in input, out WindowInput canvas) && window.HandleWheel(in canvas, notches);

    private InGameWindow? Top => _surface.State.IsVisible ? _windows.Current : null;

    private bool TryToCanvas(in WindowInput input, out WindowInput canvas)
    {
        (Vector2 mouse, int width, int height) = _surface.ToCanvas(input.Mouse, input.ViewportWidth, input.ViewportHeight);
        canvas = input with { Mouse = mouse, ViewportWidth = width, ViewportHeight = height };
        return input.ViewportWidth > 0 && input.ViewportHeight > 0;
    }

    /// <summary>Opens the world map (the minimap click and screenshot previews).</summary>
    public void OpenWorldMapModal() => _worldMap.OpenWorldMapModal();

    /// <summary>Opens the Codex window locally (ADR-079).</summary>
    public void OpenCodexModal() => _codex.Open();

    /// <summary>Opens the pet window (ADR-104).</summary>
    public void OpenPetModal(IPetSession pets)
    {
        ArgumentNullException.ThrowIfNull(pets);
        _pets.Open(pets);
    }

    /// <summary>Gets whether the status effect details panel is open.</summary>
    public bool IsStatusEffectDetailsOpen => _statusEffects.IsStatusEffectDetailsOpen;
}
