// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Crafting;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The gain over the crafting stage: it follows how many the player has of what the chosen recipe makes.</summary>
public sealed class CraftResultTests
{
    private readonly CraftResult _result = new();

    [Fact]
    public void A_rise_of_the_owned_number_is_shown_for_half_a_second()
    {
        _result.Follow(1U, 2, time: 0f).Should().BeTrue("the thing came to the stage");
        _result.Rise(0f).Should().Be(0);

        _result.Follow(1U, 5, time: 1f).Should().BeTrue("the thing grew");

        _result.Rise(1.4f).Should().Be(3);
        _result.Rise(1f + CraftResult.RiseSeconds).Should().Be(0);
    }

    [Fact]
    public void Rises_that_follow_at_once_add_up()
    {
        _ = _result.Follow(1U, 0, time: 0f);
        _ = _result.Follow(1U, 1, time: 1f);
        _ = _result.Follow(1U, 2, time: 1.1f);

        _result.Rise(1.1f).Should().Be(2);
    }

    [Fact]
    public void Another_recipe_a_loss_or_a_window_opened_again_shows_no_rise()
    {
        _ = _result.Follow(1U, 0, time: 0f);

        _ = _result.Follow(2U, 9, time: 1f);
        _result.Rise(1f).Should().Be(0);
        _result.Follow(2U, 4, time: 2f).Should().BeFalse();
        _result.Rise(2f).Should().Be(0);
        _result.Forget();
        _ = _result.Follow(2U, 7, time: 3f);
        _result.Rise(3f).Should().Be(0);
    }
}
