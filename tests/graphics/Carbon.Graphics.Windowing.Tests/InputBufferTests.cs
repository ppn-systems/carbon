// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Windowing.Tests;

public sealed class InputBufferTests
{
    [Fact]
    public void Update_WhenKeyDownArrivesBeforeTick_ExposesPressedOnFirstTickAndHeldOnSecond()
    {
        // Arrange
        InputBuffer input = new();

        // Act - a key goes down before GameWindow.OnUpdate advances the frame
        input.PressKey(Key.Number1);
        input.Advance();

        // Assert Frame 1: edge press detected
        input.Keyboard.IsKeyPressed(Key.Number1).Should().BeTrue();
        input.Keyboard.IsKeyDown(Key.Number1).Should().BeTrue();

        // Act Frame 2: held without new events
        input.Advance();

        // Assert Frame 2: no longer pressed, still down
        input.Keyboard.IsKeyPressed(Key.Number1).Should().BeFalse();
        input.Keyboard.IsKeyDown(Key.Number1).Should().BeTrue();

        // Act Frame 3: the key comes up before the frame advances
        input.ReleaseKey(Key.Number1);
        input.Advance();

        // Assert Frame 3: edge release detected
        input.Keyboard.IsKeyPressed(Key.Number1).Should().BeFalse();
        input.Keyboard.IsKeyDown(Key.Number1).Should().BeFalse();
    }

    [Fact]
    public void Update_WhenSubFrameTapOccursBeforeTick_StillExposesPressedOnTick()
    {
        // Arrange
        InputBuffer input = new();

        // Act - both press and release arrive before a single Advance()
        input.PressKey(Key.Space);
        input.ReleaseKey(Key.Space);
        input.Advance();

        // Assert Frame 1
        input.Keyboard.IsKeyPressed(Key.Space).Should().BeTrue();
        input.Keyboard.IsKeyDown(Key.Space).Should().BeTrue();

        // Act Frame 2
        input.Advance();

        // Assert Frame 2
        input.Keyboard.IsKeyPressed(Key.Space).Should().BeFalse();
        input.Keyboard.IsKeyDown(Key.Space).Should().BeFalse();
    }

    [Fact]
    public void Update_WhenMouseDownArrivesBeforeTick_ExposesMouseButtonPressedAndDelta()
    {
        // Arrange
        InputBuffer input = new();

        // Act
        input.MoveCursor(new Vector2(120f, 80f));
        input.PressButton(MouseButton.Left);
        input.Advance();

        // Assert Frame 1
        input.Mouse.IsButtonPressed(MouseButton.Left).Should().BeTrue();
        input.Mouse.IsButtonDown(MouseButton.Left).Should().BeTrue();
        input.Mouse.Position.Should().Be(new Vector2(120f, 80f));

        // Act Frame 2
        input.ReleaseButton(MouseButton.Left);
        input.Advance();

        // Assert Frame 2
        input.Mouse.IsButtonPressed(MouseButton.Left).Should().BeFalse();
    }

    [Fact]
    public void FullscreenShortcut_F11_IsAnOrdinaryKey()
    {
        InputBuffer input = new();
        int raised = 0;
        input.FullscreenShortcutPressed += () => raised++;

        input.PressKey(Key.F11);
        input.Advance();

        raised.Should().Be(0, "the game binds it");
        input.Keyboard.IsKeyPressed(Key.F11).Should().BeTrue();
    }

    [Theory]
    [InlineData(Key.AltLeft, Key.Enter)]
    [InlineData(Key.AltRight, Key.KeypadEnter)]
    public void FullscreenShortcut_AltEnter_RaisesAndHidesTheEnter(Key alt, Key enter)
    {
        InputBuffer input = new();
        int raised = 0;
        input.FullscreenShortcutPressed += () => raised++;

        input.PressKey(alt);
        input.PressKey(enter);
        input.Advance();

        raised.Should().Be(1);
        input.Keyboard.IsKeyPressed(enter).Should().BeFalse();
        input.Keyboard.IsKeyDown(enter).Should().BeFalse();

        // Letting Alt go first does not turn the still held Enter into a press.
        input.ReleaseKey(alt);
        input.PressKey(enter);
        input.Advance();
        input.Keyboard.IsKeyDown(enter).Should().BeFalse();

        // The next Enter is an ordinary one.
        input.ReleaseKey(enter);
        input.PressKey(enter);
        input.Advance();
        input.Keyboard.IsKeyPressed(enter).Should().BeTrue();
        raised.Should().Be(1);
    }

    [Theory]
    [InlineData(Key.Backspace, EditingKey.Backspace)]
    [InlineData(Key.Delete, EditingKey.Delete)]
    [InlineData(Key.Left, EditingKey.Left)]
    [InlineData(Key.Right, EditingKey.Right)]
    [InlineData(Key.Home, EditingKey.Home)]
    [InlineData(Key.End, EditingKey.End)]
    public void EditingKeyTyped_OncePerPress_InOrderWithTheLetters(Key key, EditingKey expected)
    {
        InputBuffer input = new();
        List<object> typed = [];
        input.CharacterReceived += ch => typed.Add(ch);
        input.EditingKeyTyped += press => typed.Add(press);

        input.TypeCharacter('a');
        input.PressKey(key);
        input.PressKey(key);
        input.TypeCharacter('b');
        input.ReleaseKey(key);
        input.PressKey(Key.ControlRight);
        input.PressKey(key);

        typed.Should().Equal('a', new EditingKeyPress(expected), 'b', new EditingKeyPress(expected, Control: true));
    }

    [Fact]
    public void Advance_ScrollWithinAFrame_AddsUpAndIsGoneTheNext()
    {
        InputBuffer input = new(new Vector2(3f, 4f));
        input.Advance();
        input.Mouse.PreviousPosition.Should().Be(new Vector2(3f, 4f), "the cursor it starts with is no motion");

        input.Scroll(new Vector2(0f, 1f));
        input.Scroll(new Vector2(0.5f, 2f));
        input.Advance();

        input.Mouse.ScrollDelta.Should().Be(new Vector2(0.5f, 3f));

        input.Advance();

        input.Mouse.ScrollDelta.Should().Be(Vector2.Zero);
    }

    [Fact]
    public void Advance_ASteadyStateFrame_AllocatesNothing()
    {
        InputBuffer input = new();
        input.EditingKeyTyped += static _ => { };
        void Frame(int index)
        {
            input.PressKey(Key.ControlLeft);
            input.PressKey(Key.Left);
            input.PressButton(MouseButton.Left);
            input.MoveCursor(new Vector2(1f, 2f));
            input.Scroll(new Vector2(0f, 1f));
            input.Advance();
            input.ReleaseKey(Key.Left);
            input.ReleaseButton(MouseButton.Left);
        }

        AllocationProbe.Measure(1000, 100, Frame).Bytes.Should().Be(0);
    }
}
