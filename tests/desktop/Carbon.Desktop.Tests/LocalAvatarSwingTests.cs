// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-136 D2: the swing on record says which structure push answers the hero's blow.</summary>
public sealed class LocalAvatarSwingTests
{
    [Fact]
    public void TryAnswerSwing_AfterOneAnswer_IsUsedUp()
    {
        LocalAvatar avatar = new(new ReplicatedWorld());
        avatar.RecordSwing(new Vector2(3.5f * 32f, 4.5f * 32f), 10.0);

        avatar.TryAnswerSwing(5, 4, 32f, 10.1).Should().BeFalse("that is another tile");
        avatar.TryAnswerSwing(3, 4, 32f, 10.1).Should().BeTrue();
        avatar.TryAnswerSwing(3, 4, 32f, 10.5).Should().BeFalse("a repair that follows is not the swing's answer");
    }

    [Fact]
    public void TryAnswerHarvest_AfterOneAnswer_IsUsedUp()
    {
        LocalAvatar avatar = new(new ReplicatedWorld());
        avatar.RecordHarvest(3, 4, 10.0);

        avatar.TryAnswerHarvest(5, 4, 10.1).Should().BeFalse("that is another tile");
        avatar.TryAnswerHarvest(3, 4, 10.1).Should().BeTrue();
        avatar.TryAnswerHarvest(3, 4, 10.5).Should().BeFalse("a second blow is somebody else's");
    }

    [Theory]
    [InlineData(12.0, true)]
    [InlineData(12.1, false)]
    public void TryAnswerHarvest_AfterTwoSeconds_IsNotTheHeros(double now, bool answers)
    {
        LocalAvatar avatar = new(new ReplicatedWorld());
        avatar.RecordHarvest(3, 4, 10.0);

        avatar.TryAnswerHarvest(3, 4, now).Should().Be(answers);
    }
}
