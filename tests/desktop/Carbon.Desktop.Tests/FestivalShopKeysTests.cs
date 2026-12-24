// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The festival shop's footer names the keys that work there: focus moves with Tab, not with the arrows.</summary>
public sealed class FestivalShopKeysTests
{
    [Fact]
    public void KeyHint_NamesTheFocusKeys()
    {
        string hint = GameText.Get("season.shop.keys");

        hint.Should().Contain("Tab").And.Contain("Enter").And.Contain("Esc");
    }
}
