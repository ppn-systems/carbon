// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Windowing.Abstractions;
using Silk.NET.Input;

namespace Carbon.Graphics.Windowing.Input;

/// <summary>
/// Manages and listens to hardware input devices from Silk.NET, buffering states for zero-allocation tick querying.
/// </summary>
public sealed class InputState : IInputState, IDisposable
{
    private const int MaxKeys = 512;
    private const int MaxMouseButtons = 16;

    private readonly Silk.NET.Input.IInputContext _silkInput;
    private readonly IKeyboard? _keyboard;
    private readonly IMouse? _mouse;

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
    private bool _disposed;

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

    /// <summary>Reads the cursor position again: a display mode change moves the window under a still mouse.</summary>
    public void RefreshMousePosition()
    {
        if (!_disposed && _mouse is not null)
        {
            _liveMousePos = new Vector2(_mouse.Position.X, _mouse.Position.Y);
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="InputState"/> class wrapping a Silk.NET input context.
    /// </summary>
    /// <param name="silkInput">The Silk.NET input context.</param>
    public InputState(Silk.NET.Input.IInputContext silkInput)
    {
        _silkInput = silkInput ?? throw new ArgumentNullException(nameof(silkInput));

        if (_silkInput.Keyboards.Count > 0)
        {
            _keyboard = _silkInput.Keyboards[0];
            _keyboard.KeyDown += this.OnKeyDown;
            _keyboard.KeyUp += this.OnKeyUp;
            _keyboard.KeyChar += this.OnKeyChar;
        }

        if (_silkInput.Mice.Count > 0)
        {
            _mouse = _silkInput.Mice[0];
            _mouse.MouseDown += this.OnMouseDown;
            _mouse.MouseUp += this.OnMouseUp;
            _mouse.MouseMove += this.OnMouseMove;
            _mouse.Scroll += this.OnMouseScroll;
            _liveMousePos = new Vector2(_mouse.Position.X, _mouse.Position.Y);
            _currentMousePos = _liveMousePos;
            _previousMousePos = _currentMousePos;
        }

        _keyboardSnapshot = new KeyboardSnapshot(_currentKeys, _previousKeys);
        _mouseSnapshot = new MouseSnapshot(_currentMousePos, _previousMousePos, Vector2.Zero, _currentButtons, _previousButtons);
    }

    /// <summary>Puts <paramref name="text"/> on the clipboard the keyboard reaches; <see langword="false"/> when it did not take it.</summary>
    public bool TrySetClipboard(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (_disposed || _keyboard is null)
        {
            return false;
        }

        try
        {
            _keyboard.ClipboardText = text;
            return true;
        }
        catch (Silk.NET.GLFW.GlfwException)
        {
            return false;
        }
    }

    /// <summary>
    /// Advances input state buffers at the beginning of each frame tick.
    /// Zero heap allocation.
    /// </summary>
    public void Update()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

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

    private void OnKeyDown(IKeyboard keyboard, Key key, int keyCode)
    {
        if (_disposed)
        {
            return;
        }

        int idx = (int)key;
        if (idx >= 0 && idx < MaxKeys)
        {
            // Only the change from up to down is a press; an auto-repeated key-down is not.
            if (_swallowedKeys[idx])
            {
                return;
            }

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
    }

    private void OnKeyUp(IKeyboard keyboard, Key key, int keyCode)
    {
        if (_disposed)
        {
            return;
        }

        int idx = (int)key;
        if (idx >= 0 && idx < MaxKeys)
        {
            _liveKeys[idx] = false;
            _swallowedKeys[idx] = false;
        }
    }

    private void OnKeyChar(IKeyboard keyboard, char character)
    {
        if (!_disposed)
        {
            this.CharacterReceived?.Invoke(character);
        }
    }

    private void OnMouseDown(IMouse mouse, MouseButton button)
    {
        if (_disposed)
        {
            return;
        }

        int idx = (int)button;
        if (idx >= 0 && idx < MaxMouseButtons)
        {
            _liveButtons[idx] = true;
            _pressedButtonLatch[idx] = true;
        }
    }

    private void OnMouseUp(IMouse mouse, MouseButton button)
    {
        if (_disposed)
        {
            return;
        }

        int idx = (int)button;
        if (idx >= 0 && idx < MaxMouseButtons)
        {
            _liveButtons[idx] = false;
        }
    }

    private void OnMouseMove(IMouse mouse, Vector2 position)
    {
        if (!_disposed)
        {
            _liveMousePos = position;
        }
    }

    private void OnMouseScroll(IMouse mouse, ScrollWheel wheel)
    {
        if (!_disposed)
        {
            _accumulatedScroll += new Vector2(wheel.X, wheel.Y);
        }
    }

    /// <summary>
    /// Releases subscribed event listeners.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_keyboard is not null)
        {
            _keyboard.KeyDown -= this.OnKeyDown;
            _keyboard.KeyUp -= this.OnKeyUp;
            _keyboard.KeyChar -= this.OnKeyChar;
        }

        if (_mouse is not null)
        {
            _mouse.MouseDown -= this.OnMouseDown;
            _mouse.MouseUp -= this.OnMouseUp;
            _mouse.MouseMove -= this.OnMouseMove;
            _mouse.Scroll -= this.OnMouseScroll;
        }

        _silkInput.Dispose();
        GC.SuppressFinalize(this);
    }
}
