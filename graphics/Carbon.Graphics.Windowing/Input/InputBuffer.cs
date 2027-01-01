// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Graphics.Windowing.Input;

/// <summary>
/// Gathers what a keyboard and a mouse are told between two frames, and shows each frame as one snapshot. It knows no device: whatever listens to
/// one tells it of presses, releases, moves, letters and scrolling.
/// </summary>
public sealed class InputBuffer : IInputState
{
    private const int MaxKeys = 512;
    private const int MaxMouseButtons = 16;

    private readonly bool[] _liveKeys = new bool[MaxKeys];
    private readonly bool[] _pressedKeyLatch = new bool[MaxKeys];
    private readonly bool[] _currentKeys = new bool[MaxKeys];
    private readonly bool[] _previousKeys = new bool[MaxKeys];
    private readonly bool[] _swallowedKeys = new bool[MaxKeys];

    private readonly bool[] _liveButtons = new bool[MaxMouseButtons];
    private readonly bool[] _pressedButtonLatch = new bool[MaxMouseButtons];
    private readonly bool[] _currentButtons = new bool[MaxMouseButtons];
    private readonly bool[] _previousButtons = new bool[MaxMouseButtons];

    private Vector2 _liveMousePos;
    private Vector2 _currentMousePos;
    private Vector2 _previousMousePos;
    private Vector2 _accumulatedScroll;

    private KeyboardSnapshot _keyboardSnapshot;
    private MouseSnapshot _mouseSnapshot;

    /// <summary>Initializes a new instance of the <see cref="InputBuffer"/> class with nothing held.</summary>
    /// <param name="cursor">Where the cursor is to begin with, so the first frame shows no motion.</param>
    public InputBuffer(Vector2 cursor = default)
    {
        _liveMousePos = cursor;
        _currentMousePos = cursor;
        _previousMousePos = cursor;
        _keyboardSnapshot = new KeyboardSnapshot(_currentKeys, _previousKeys);
        _mouseSnapshot = new MouseSnapshot(_currentMousePos, _previousMousePos, Vector2.Zero, _currentButtons, _previousButtons);
    }

    /// <inheritdoc/>
    public KeyboardSnapshot Keyboard => _keyboardSnapshot;

    /// <inheritdoc/>
    public MouseSnapshot Mouse => _mouseSnapshot;

    /// <inheritdoc/>
    public event Action<char>? CharacterReceived;

    /// <inheritdoc/>
    public event Action<EditingKeyPress>? EditingKeyTyped;

    /// <summary>
    /// Occurs once per Alt+Enter press; any other full screen key is the game's to read. The Enter of Alt+Enter never reaches <see cref="Keyboard"/>, so it does
    /// not also open the chat or confirm a dialog.
    /// </summary>
    public event Action? FullscreenShortcutPressed;

    /// <summary>A key went down, or repeats because it is held.</summary>
    public void PressKey(Key key)
    {
        int idx = (int)key;
        if (idx < 0 || idx >= MaxKeys || _swallowedKeys[idx])
        {
            return;
        }

        // Only the change from up to down is a press; an auto-repeated key-down is not.
        bool pressed = !_liveKeys[idx];
        bool altEnter = (key == Key.Enter || key == Key.KeypadEnter) &&
            (_liveKeys[(int)Key.AltLeft] || _liveKeys[(int)Key.AltRight]);
        if (altEnter)
        {
            if (pressed)
            {
                this.FullscreenShortcutPressed?.Invoke();
            }

            // Neither held nor latched, so no frame sees it, and its repeats are ignored until it is released.
            _swallowedKeys[idx] = true;
            return;
        }

        _liveKeys[idx] = true;
        _pressedKeyLatch[idx] = true;
        EditingKey editing = (EditingKey)key;
        if (pressed && Enum.IsDefined(editing))
        {
            bool control = _liveKeys[(int)Key.ControlLeft] || _liveKeys[(int)Key.ControlRight];
            this.EditingKeyTyped?.Invoke(new EditingKeyPress(editing, control));
        }
    }

    /// <summary>A key came up.</summary>
    public void ReleaseKey(Key key)
    {
        int idx = (int)key;
        if (idx >= 0 && idx < MaxKeys)
        {
            _liveKeys[idx] = false;
            _swallowedKeys[idx] = false;
        }
    }

    /// <summary>A letter was typed; it is passed on at once, in order with <see cref="EditingKeyTyped"/>.</summary>
    public void TypeCharacter(char character) => this.CharacterReceived?.Invoke(character);

    /// <summary>A mouse button went down.</summary>
    public void PressButton(MouseButton button)
    {
        int idx = (int)button;
        if (idx >= 0 && idx < MaxMouseButtons)
        {
            _liveButtons[idx] = true;
            _pressedButtonLatch[idx] = true;
        }
    }

    /// <summary>A mouse button came up.</summary>
    public void ReleaseButton(MouseButton button)
    {
        int idx = (int)button;
        if (idx >= 0 && idx < MaxMouseButtons)
        {
            _liveButtons[idx] = false;
        }
    }

    /// <summary>The cursor is at <paramref name="position"/>, in window screen coordinates.</summary>
    public void MoveCursor(Vector2 position) => _liveMousePos = position;

    /// <summary>The wheel turned by <paramref name="delta"/> ticks; turns within a frame add up.</summary>
    public void Scroll(Vector2 delta) => _accumulatedScroll += delta;

    /// <summary>
    /// Makes what was told since the last call the current frame. A press that was also released in between still shows as down for this one frame.
    /// Zero heap allocation.
    /// </summary>
    public void Advance()
    {
        // Shift the previous frame's snapshot state before latching incoming events
        Array.Copy(_currentKeys, _previousKeys, MaxKeys);
        Array.Copy(_currentButtons, _previousButtons, MaxMouseButtons);
        _previousMousePos = _currentMousePos;

        for (int i = 0; i < MaxKeys; i++)
        {
            _currentKeys[i] = _liveKeys[i] || _pressedKeyLatch[i];
            _pressedKeyLatch[i] = false;
        }

        for (int i = 0; i < MaxMouseButtons; i++)
        {
            _currentButtons[i] = _liveButtons[i] || _pressedButtonLatch[i];
            _pressedButtonLatch[i] = false;
        }

        _currentMousePos = _liveMousePos;

        Vector2 scrollDelta = _accumulatedScroll;
        _accumulatedScroll = Vector2.Zero;

        _keyboardSnapshot = new KeyboardSnapshot(_currentKeys, _previousKeys);
        _mouseSnapshot = new MouseSnapshot(_currentMousePos, _previousMousePos, scrollDelta, _currentButtons, _previousButtons);
    }
}
