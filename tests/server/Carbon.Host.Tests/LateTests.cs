// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class LateTests
{
    [Fact]
    public void Value_BeforeItIsSet_Throws()
    {
        Late<object> late = new();

        Action read = () => _ = late.Value;

        read.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Set_Twice_ThrowsAndKeepsTheFirst()
    {
        Late<object> late = new();
        object first = new();
        late.Set(first);

        Action again = () => late.Set(new object());

        again.Should().Throw<InvalidOperationException>();
        late.Value.Should().BeSameAs(first);
    }
}
