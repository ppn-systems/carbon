// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Graphics.Windowing.Input;
using Carbon.Graphics.Windowing.Silk.Input;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Library = Silk.NET.Input;

namespace Carbon.Graphics.Windowing.Silk.Tests;

/// <summary>
/// Where this repository's input types meet the library's: the numbers agree, so <see cref="InputState"/> translates by a cast, and what the
/// devices say arrives. The one test file that names the library (<c>InputLibraryBoundaryTests</c>).
/// </summary>
public sealed class SilkInputTests
{
    [Fact]
    public void Key_NamesAndNumbers_AreThoseOfTheLibrary() => ShouldMatch<Key, Library.Key>();

    [Fact]
    public void MouseButton_NamesAndNumbers_AreThoseOfTheLibrary() => ShouldMatch<MouseButton, Library.MouseButton>();

    [Fact]
    public void TheDevices_AreHeardInOurTypes()
    {
        (Library.IInputContext context, Library.IKeyboard keyboard, Library.IMouse mouse) = CreateFakeInputContext();
        using InputState input = new(context);
        List<object> typed = [];
        int fullscreen = 0;
        input.CharacterReceived += ch => typed.Add(ch);
        input.EditingKeyTyped += press => typed.Add(press);
        input.FullscreenShortcutPressed += () => fullscreen++;

        keyboard.KeyChar += Raise.Event<Action<Library.IKeyboard, char>>(keyboard, 'a');
        keyboard.KeyDown += Raise.Event<Action<Library.IKeyboard, Library.Key, int>>(keyboard, Library.Key.Backspace, 0);
        keyboard.KeyDown += Raise.Event<Action<Library.IKeyboard, Library.Key, int>>(keyboard, Library.Key.AltLeft, 0);
        keyboard.KeyDown += Raise.Event<Action<Library.IKeyboard, Library.Key, int>>(keyboard, Library.Key.Enter, 0);
        mouse.MouseMove += Raise.Event<Action<Library.IMouse, Vector2>>(mouse, new Vector2(120f, 80f));
        mouse.MouseDown += Raise.Event<Action<Library.IMouse, Library.MouseButton>>(mouse, Library.MouseButton.Right);
        mouse.Scroll += Raise.Event<Action<Library.IMouse, Library.ScrollWheel>>(mouse, new Library.ScrollWheel(1f, 2f));
        input.Update();

        typed.Should().Equal('a', new EditingKeyPress(EditingKey.Backspace));
        fullscreen.Should().Be(1);
        input.Keyboard.IsKeyPressed(Key.Backspace).Should().BeTrue();
        input.Mouse.IsButtonPressed(MouseButton.Right).Should().BeTrue();
        input.Mouse.Position.Should().Be(new Vector2(120f, 80f));
        input.Mouse.ScrollDelta.Should().Be(new Vector2(1f, 2f));

        keyboard.KeyUp += Raise.Event<Action<Library.IKeyboard, Library.Key, int>>(keyboard, Library.Key.Backspace, 0);
        mouse.MouseUp += Raise.Event<Action<Library.IMouse, Library.MouseButton>>(mouse, Library.MouseButton.Right);
        input.Update();

        input.Keyboard.IsKeyDown(Key.Backspace).Should().BeFalse();
        input.Mouse.IsButtonDown(MouseButton.Right).Should().BeFalse();
    }

    [Fact]
    public void Dispose_WhenCalledTwice_DisposesContextOnceAndThrowsOnUpdate()
    {
        (Library.IInputContext context, _, _) = CreateFakeInputContext();
        InputState input = new(context);

        input.Dispose();
        input.Dispose();

        context.Received(1).Dispose();
        Action act = input.Update;
        act.Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void RefreshMousePosition_ReadsTheCursorAgain()
    {
        (Library.IInputContext context, _, Library.IMouse mouse) = CreateFakeInputContext();
        using InputState input = new(context);

        mouse.Position.Returns(new Vector2(40f, 60f));
        input.RefreshMousePosition();
        input.Update();

        input.Mouse.Position.Should().Be(new Vector2(40f, 60f));
    }

    private static (Library.IInputContext Context, Library.IKeyboard Keyboard, Library.IMouse Mouse) CreateFakeInputContext()
    {
        Library.IInputContext context = Substitute.For<Library.IInputContext>();
        Library.IKeyboard keyboard = Substitute.For<Library.IKeyboard>();
        Library.IMouse mouse = Substitute.For<Library.IMouse>();
        mouse.Position.Returns(Vector2.Zero);

        context.Keyboards.Returns([keyboard]);
        context.Mice.Returns([mouse]);

        return (context, keyboard, mouse);
    }

    // Names in the order declared by number, the number of each name, and what each number is written as: KeyCapture walks
    // the values and the settings pages write the names, so all three must be the library's.
    private static void ShouldMatch<TOurs, TTheirs>()
        where TOurs : struct, Enum
        where TTheirs : struct, Enum
    {
        Numbered<TOurs>().Should().Equal(Numbered<TTheirs>());
        Enum.GetValues<TOurs>().Select(static value => value.ToString())
            .Should().Equal(Enum.GetValues<TTheirs>().Select(static value => value.ToString()));
    }

    private static IEnumerable<(string Name, int Number)> Numbered<T>()
        where T : struct, Enum =>
        Enum.GetNames<T>().Select(static name => (name, Convert.ToInt32(Enum.Parse<T>(name), System.Globalization.CultureInfo.InvariantCulture)));
}
