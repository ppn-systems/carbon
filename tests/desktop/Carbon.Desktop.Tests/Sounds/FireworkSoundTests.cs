// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Activities;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Sounds;

/// <summary>A firework is heard to rise and to burst, once each (prompt 337 D5).</summary>
public sealed class FireworkSoundTests
{
    [Theory]
    [InlineData(1f / 120f)]
    [InlineData(1f / 30f)]
    [InlineData(1f / 8f)]
    public void A_firework_rises_and_bursts_once_at_any_frame_rate(float frame)
    {
        SoundHarness harness = new();
        FireworkView[] sky = new FireworkView[2];
        for (float age = 0f; age < 2.4f; age += frame)
        {
            sky[0] = new FireworkView(new Vector2(100f, 0f), 1, age, 7);
            sky[1] = new FireworkView(new Vector2(-100f, 0f), 2, age, 8);
            harness.World.Fireworks = sky;
            harness.Step(frame);
        }

        harness.Sound.Count("firework_rise").Should().Be(2);
        harness.Sound.Count("firework_burst").Should().Be(2);
    }

    [Fact]
    public void A_firework_found_in_the_sky_does_not_rise()
    {
        SoundHarness harness = new();
        harness.World.Fireworks = new[] { new FireworkView(Vector2.Zero, 1, 0.4f, 3) };
        harness.Step();

        harness.Sound.Started.Should().BeEmpty();

        harness.World.Fireworks = new[] { new FireworkView(Vector2.Zero, 1, FireworkView.RiseSeconds, 3) };
        harness.Step();

        harness.Sound.Started.Should().ContainSingle().Which.Should().StartWith("firework_burst");
    }

    [Fact]
    public void A_show_found_after_its_bursts_is_silent()
    {
        SoundHarness harness = new();
        harness.World.Fireworks = new[]
        {
            new FireworkView(Vector2.Zero, 1, FireworkView.RiseSeconds + 0.5f, 3),
            new FireworkView(Vector2.Zero, 1, 2.3f, 4),
        };
        harness.Run(1f);

        harness.Sound.Started.Should().BeEmpty();
    }
}
