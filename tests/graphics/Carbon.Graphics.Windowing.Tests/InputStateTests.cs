// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Graphics.Windowing.Tests;

public sealed class InputStateTests
{
    private static (IInputContext Context, IKeyboard Keyboard, IMouse Mouse) CreateFakeInputContext()
    {
        IInputContext context = Substitute.For<IInputContext>();
        IKeyboard keyboard = Substitute.For<IKeyboard>();
        IMouse mouse = Substitute.For<IMouse>();
        mouse.Position.Returns(Vector2.Zero);

        context.Keyboards.Returns([keyboard]);
        context.Mice.Returns([mouse]);

        return (context, keyboard, mouse);
    }

    [Fact]
    public void Update_WhenKeyDownArrivesBeforeTick_ExposesPressedOnFirstTickAndHeldOnSecond()
    {
        // Arrange
        (IInputContext context, IKeyboard keyboard, _) = CreateFakeInputContext();
        using InputState input = new(context);

        // Act - simulate Silk.NET delivering KeyDown before GameWindow.OnUpdate calls InputState.Update()
        keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, Key.Number1, 0);
        input.Update();

        // Assert Frame 1: edge press detected
        input.Keyboard.IsKeyPressed(Key.Number1).Should().BeTrue();
        input.Keyboard.IsKeyDown(Key.Number1).Should().BeTrue();

        // Act Frame 2: held without new events
        input.Update();

        // Assert Frame 2: no longer pressed, still down
        input.Keyboard.IsKeyPressed(Key.Number1).Should().BeFalse();
        input.Keyboard.IsKeyDown(Key.Number1).Should().BeTrue();

        // Act Frame 3: KeyUp before Update()
        keyboard.KeyUp += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, Key.Number1, 0);
        input.Update();

        // Assert Frame 3: edge release detected
        input.Keyboard.IsKeyPressed(Key.Number1).Should().BeFalse();
        input.Keyboard.IsKeyDown(Key.Number1).Should().BeFalse();
    }

    [Fact]
    public void Update_WhenSubFrameTapOccursBeforeTick_StillExposesPressedOnTick()
    {
        // Arrange
        (IInputContext context, IKeyboard keyboard, _) = CreateFakeInputContext();
        using InputState input = new(context);

        // Act - both press and release arrive before a single Update()
        keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, Key.Space, 0);
        keyboard.KeyUp += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, Key.Space, 0);
        input.Update();

        // Assert Frame 1
        input.Keyboard.IsKeyPressed(Key.Space).Should().BeTrue();
        input.Keyboard.IsKeyDown(Key.Space).Should().BeTrue();

        // Act Frame 2
        input.Update();

        // Assert Frame 2
        input.Keyboard.IsKeyPressed(Key.Space).Should().BeFalse();
        input.Keyboard.IsKeyDown(Key.Space).Should().BeFalse();
    }

    [Fact]
    public void Update_WhenMouseDownArrivesBeforeTick_ExposesMouseButtonPressedAndDelta()
    {
        // Arrange
        (IInputContext context, _, IMouse mouse) = CreateFakeInputContext();
        using InputState input = new(context);

        // Act
        mouse.MouseMove += Raise.Event<Action<IMouse, Vector2>>(mouse, new Vector2(120f, 80f));
        mouse.MouseDown += Raise.Event<Action<IMouse, MouseButton>>(mouse, MouseButton.Left);
        input.Update();

        // Assert Frame 1
        input.Mouse.IsButtonPressed(MouseButton.Left).Should().BeTrue();
        input.Mouse.IsButtonDown(MouseButton.Left).Should().BeTrue();
        input.Mouse.Position.Should().Be(new Vector2(120f, 80f));

        // Act Frame 2
        mouse.MouseUp += Raise.Event<Action<IMouse, MouseButton>>(mouse, MouseButton.Left);
        input.Update();

        // Assert Frame 2
        input.Mouse.IsButtonPressed(MouseButton.Left).Should().BeFalse();
    }

    [Fact]
    public void Dispose_WhenCalledTwice_DisposesContextOnceAndThrowsOnUpdate()
    {
        (IInputContext context, _, _) = CreateFakeInputContext();
        InputState input = new(context);

        input.Dispose();
        input.Dispose();

        context.Received(1).Dispose();
        Action act = input.Update;
        act.Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void FullscreenShortcut_F11_IsAnOrdinaryKey()
    {
        (IInputContext context, IKeyboard keyboard, _) = CreateFakeInputContext();
        using InputState input = new(context);
        int raised = 0;
        input.FullscreenShortcutPressed += () => raised++;

        keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, Key.F11, 0);
        input.Update();

        raised.Should().Be(0, "the game binds it");
        input.Keyboard.IsKeyPressed(Key.F11).Should().BeTrue();
    }

    [Theory]
    [InlineData(Key.AltLeft, Key.Enter)]
    [InlineData(Key.AltRight, Key.KeypadEnter)]
    public void FullscreenShortcut_AltEnter_RaisesAndHidesTheEnter(Key alt, Key enter)
    {
        (IInputContext context, IKeyboard keyboard, _) = CreateFakeInputContext();
        using InputState input = new(context);
        int raised = 0;
        input.FullscreenShortcutPressed += () => raised++;

        keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, alt, 0);
        keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, enter, 0);
        input.Update();

        raised.Should().Be(1);
        input.Keyboard.IsKeyPressed(enter).Should().BeFalse();
        input.Keyboard.IsKeyDown(enter).Should().BeFalse();

        // Letting Alt go first does not turn the still held Enter into a press.
        keyboard.KeyUp += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, alt, 0);
        keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, enter, 0);
        input.Update();
        input.Keyboard.IsKeyDown(enter).Should().BeFalse();

        // The next Enter is an ordinary one.
        keyboard.KeyUp += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, enter, 0);
        keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, enter, 0);
        input.Update();
        input.Keyboard.IsKeyPressed(enter).Should().BeTrue();
        raised.Should().Be(1);
    }

    [Fact]
    public void RefreshMousePosition_ReadsTheCursorAgain()
    {
        (IInputContext context, _, IMouse mouse) = CreateFakeInputContext();
        using InputState input = new(context);

        mouse.Position.Returns(new Vector2(40f, 60f));
        input.RefreshMousePosition();
        input.Update();

        input.Mouse.Position.Should().Be(new Vector2(40f, 60f));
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
        (IInputContext context, IKeyboard keyboard, _) = CreateFakeInputContext();
        using InputState input = new(context);
        List<object> typed = [];
        input.CharacterReceived += ch => typed.Add(ch);
        input.EditingKeyTyped += press => typed.Add(press);

        keyboard.KeyChar += Raise.Event<Action<IKeyboard, char>>(keyboard, 'a');
        keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, key, 0);
        keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, key, 0);
        keyboard.KeyChar += Raise.Event<Action<IKeyboard, char>>(keyboard, 'b');
        keyboard.KeyUp += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, key, 0);
        keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, Key.ControlRight, 0);
        keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, key, 0);

        typed.Should().Equal('a', new EditingKeyPress(expected), 'b', new EditingKeyPress(expected, Control: true));
    }
}
