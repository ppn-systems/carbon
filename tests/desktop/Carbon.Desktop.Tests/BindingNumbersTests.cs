// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A binding names a key or button of its own types; the client turns it into the window's by number.</summary>
public sealed class BindingNumbersTests
{
    [Fact]
    public void InputKey_EachValue_IsTheKeyOfTheSameName() => ShouldBeAmong<InputKey, Key>();

    [Fact]
    public void InputButton_EachValue_IsTheButtonOfTheSameName() => ShouldBeAmong<InputButton, MouseButton>();

    private static void ShouldBeAmong<TBinding, TWindow>()
        where TBinding : struct, Enum
        where TWindow : struct, Enum
    {
        foreach (string name in Enum.GetNames<TBinding>())
        {
            Enum.TryParse(name, out TWindow window).Should().BeTrue("the window has no {0}", name);
            Convert.ToInt32(window, System.Globalization.CultureInfo.InvariantCulture)
                .Should().Be(Convert.ToInt32(Enum.Parse<TBinding>(name), System.Globalization.CultureInfo.InvariantCulture), "{0} is bound by number", name);
        }
    }
}
