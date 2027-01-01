// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;
using GlfwException = Silk.NET.GLFW.GlfwException;
using Key = Carbon.Graphics.Windowing.Input.Key;
using MouseButton = Carbon.Graphics.Windowing.Input.MouseButton;
using SilkKey = Silk.NET.Input.Key;
using SilkMouseButton = Silk.NET.Input.MouseButton;

namespace Carbon.Graphics.Windowing.Silk.Input;

/// <summary>
/// Listens to the input devices of Silk.NET and tells an <see cref="InputBuffer"/> what they say, in the types of this repository.
/// </summary>
public sealed class InputState : IInputState, IDisposable
{
    private readonly IInputContext _silkInput;
    private readonly IKeyboard? _keyboard;
    private readonly IMouse? _mouse;
    private readonly InputBuffer _buffer;
    private bool _disposed;

    /// <inheritdoc/>
    public KeyboardSnapshot Keyboard => _buffer.Keyboard;

    /// <inheritdoc/>
    public MouseSnapshot Mouse => _buffer.Mouse;

    /// <inheritdoc/>
    public event Action<char>? CharacterReceived
    {
        add => _buffer.CharacterReceived += value;
        remove => _buffer.CharacterReceived -= value;
    }

    /// <inheritdoc/>
    public event Action<EditingKeyPress>? EditingKeyTyped
    {
        add => _buffer.EditingKeyTyped += value;
        remove => _buffer.EditingKeyTyped -= value;
    }

    /// <inheritdoc cref="InputBuffer.FullscreenShortcutPressed"/>
    public event Action? FullscreenShortcutPressed
    {
        add => _buffer.FullscreenShortcutPressed += value;
        remove => _buffer.FullscreenShortcutPressed -= value;
    }

    /// <summary>Reads the cursor position again: a display mode change moves the window under a still mouse.</summary>
    public void RefreshMousePosition()
    {
        if (!_disposed && _mouse is not null)
        {
            _buffer.MoveCursor(new Vector2(_mouse.Position.X, _mouse.Position.Y));
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="InputState"/> class wrapping a Silk.NET input context.
    /// </summary>
    /// <param name="silkInput">The Silk.NET input context.</param>
    public InputState(IInputContext silkInput)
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
        }

        _buffer = new InputBuffer(_mouse is null ? Vector2.Zero : new Vector2(_mouse.Position.X, _mouse.Position.Y));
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
        catch (GlfwException)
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
        _buffer.Advance();
    }

    private void OnKeyDown(IKeyboard keyboard, SilkKey key, int keyCode)
    {
        if (!_disposed)
        {
            _buffer.PressKey((Key)key);
        }
    }

    private void OnKeyUp(IKeyboard keyboard, SilkKey key, int keyCode)
    {
        if (!_disposed)
        {
            _buffer.ReleaseKey((Key)key);
        }
    }

    private void OnKeyChar(IKeyboard keyboard, char character)
    {
        if (!_disposed)
        {
            _buffer.TypeCharacter(character);
        }
    }

    private void OnMouseDown(IMouse mouse, SilkMouseButton button)
    {
        if (!_disposed)
        {
            _buffer.PressButton((MouseButton)button);
        }
    }

    private void OnMouseUp(IMouse mouse, SilkMouseButton button)
    {
        if (!_disposed)
        {
            _buffer.ReleaseButton((MouseButton)button);
        }
    }

    private void OnMouseMove(IMouse mouse, Vector2 position)
    {
        if (!_disposed)
        {
            _buffer.MoveCursor(position);
        }
    }

    private void OnMouseScroll(IMouse mouse, ScrollWheel wheel)
    {
        if (!_disposed)
        {
            _buffer.Scroll(new Vector2(wheel.X, wheel.Y));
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
