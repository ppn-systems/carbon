// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Maps.Caverns.Kinds;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Every kind of mine is told apart at first sight (ADR-194 D4).</summary>
public sealed class MineLookTests
{
    [Fact]
    public void EveryKind_HasALookOfItsOwn()
    {
        MineLook[] looks = [.. Enum.GetValues<MineKind>().Select(MineLooks.Of)];

        looks.Select(look => look.Floor).Should().OnlyHaveUniqueItems();
        looks.Select(look => look.Wall).Should().OnlyHaveUniqueItems();
        looks.Select(look => look.Air).Should().OnlyHaveUniqueItems();
        looks.Select(look => look.MouthLight).Should().OnlyHaveUniqueItems();
        looks.Should().OnlyContain(look => look.Sheds.Length > 0);
    }
}
