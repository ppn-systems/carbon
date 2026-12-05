// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Rendering.Hud;

namespace Carbon.Desktop.Tests;

/// <summary>The per-frame HUD label cache: one format per key change, the same string instance while the key holds.</summary>
public sealed class CachedLabelTests
{
    [Fact]
    public void Get_SameKeyTwice_ReturnsTheSameInstanceAndFormatsOnce()
    {
        CachedLabel<(string Name, int Level)> label = new();
        int formats = 0;

        string first = label.Get(("Iron Sword", 3), k => { formats++; return $"{k.Name} +{k.Level}"; });
        string second = label.Get(("Iron Sword", 3), k => { formats++; return $"{k.Name} +{k.Level}"; });

        first.Should().Be("Iron Sword +3");
        second.Should().BeSameAs(first, "an unchanged label must not allocate a new string each frame");
        formats.Should().Be(1);
    }

    [Fact]
    public void Get_KeyChanges_ReformatsWithTheNewKey()
    {
        CachedLabel<int> label = new();

        _ = label.Get(4, static q => string.Create(CultureInfo.InvariantCulture, $"x{q}"));
        string changed = label.Get(5, static q => string.Create(CultureInfo.InvariantCulture, $"x{q}"));

        changed.Should().Be("x5");
    }

    [Fact]
    public void Get_DefaultKeyOnFirstCall_StillFormats()
    {
        CachedLabel<int> label = new();

        label.Get(0, static q => string.Create(CultureInfo.InvariantCulture, $"x{q}")).Should().Be("x0", "the empty cache must not match a default key");
    }

    [Fact]
    public void Rows_ReturnsIndependentCaches()
    {
        CachedLabel<int>[] rows = CachedLabel<int>.Rows(2);

        _ = rows[0].Get(1, static q => string.Create(CultureInfo.InvariantCulture, $"{q}"));
        rows[1].Get(2, static q => string.Create(CultureInfo.InvariantCulture, $"{q}")).Should().Be("2");
        rows[0].Get(1, static q => "unused").Should().Be("1");
    }
}
