// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.Common.Toasts;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The banners of the top centre start as high as they can, stay above the hero and take turns.</summary>
public sealed class TopBannerStackTests
{
    private const int Height = 720;
    private const float Lowest = Height * TopCardStack.LowestShare;

    private static readonly TopCard s_levelUp = new(520f, 66f);
    private static readonly TopCard s_event = new(520f, 64f);
    private static readonly TopCard s_achievement = new(320f, 52f);
    private static readonly TopCard s_tall = new(420f, 150f);

    [Fact]
    public void A_lone_banner_starts_at_the_top()
    {
        TopCardStack stack = new();

        Arrange(stack, default, achievement: s_achievement);
        stack.Achievement.Should().Be(TopCardStack.TopMargin);

        Arrange(stack, default, worldEvent: s_event);
        stack.WorldEvent.Should().Be(TopCardStack.TopMargin);

        Arrange(stack, default, levelUp: s_levelUp);
        stack.LevelUp.Should().Be(TopCardStack.TopMargin);
    }

    [Fact]
    public void The_top_stack_ends_above_the_hero()
    {
        TopCardStack stack = new();

        Arrange(stack, s_tall, levelUp: s_levelUp, achievement: s_achievement);

        stack.IsHeld(TopBanner.LevelUp).Should().BeTrue("under the tall card it would end too low");
        stack.IsHeld(TopBanner.Achievement).Should().BeFalse();
        (stack.Achievement + s_achievement.Height).Should().BeLessThanOrEqualTo(Lowest);
        stack.Bottom.Should().BeLessThanOrEqualTo(Lowest);
    }

    [Fact]
    public void A_banner_on_screen_is_not_pushed_out_by_a_newer_one()
    {
        TopCardStack stack = new();
        Arrange(stack, s_tall, achievement: s_achievement);

        Arrange(stack, s_tall, levelUp: s_levelUp, achievement: s_achievement);

        stack.IsHeld(TopBanner.Achievement).Should().BeFalse();
        stack.IsHeld(TopBanner.LevelUp).Should().BeTrue();
    }

    [Fact]
    public void A_banner_that_waited_six_seconds_takes_the_oldest_ones_place()
    {
        TopCardStack stack = new();
        Arrange(stack, s_tall, achievement: s_achievement);
        for (int second = 0; second < TopBannerQueue.MaxWaitSeconds; second++)
        {
            Arrange(stack, s_tall, levelUp: s_levelUp, achievement: s_achievement);
            stack.IsHeld(TopBanner.LevelUp).Should().BeTrue();
        }

        Arrange(stack, s_tall, levelUp: s_levelUp, achievement: s_achievement);

        stack.IsEvicted(TopBanner.Achievement).Should().BeTrue();
        stack.IsHeld(TopBanner.LevelUp).Should().BeFalse();

        for (int frame = 0; frame < 3; frame++)
        {
            Arrange(stack, s_tall, levelUp: s_levelUp);
            stack.IsHeld(TopBanner.LevelUp).Should().BeFalse("once let in it stays until it leaves");
        }
    }

    private static void Arrange(TopCardStack stack, TopCard instance, TopCard levelUp = default, TopCard worldEvent = default, TopCard achievement = default) =>
        stack.Arrange(new TopCards(default, default, default, default, instance, default, levelUp, worldEvent, achievement), 248f, Height, 1f);
}
