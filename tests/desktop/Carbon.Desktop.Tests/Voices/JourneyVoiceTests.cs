// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Audio.Voices.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class JourneyVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Theory]
    [InlineData("cave", WorldKind.Dungeon, "airship")]
    [InlineData("warfield", WorldKind.TownHub, "portal")]
    public void Update_LeavingTheTown_TakesTheAirshipUnlessForAnArena(string to, WorldKind kind, string clip)
    {
        JourneyVoice voice = new(_stage.Audio);
        Surroundings town = new() { WorldId = "skyhaven", WorldKind = WorldKind.TownHub };

        voice.Update(town with { WorldId = to, WorldKind = kind }, town).Should().BeTrue();

        _stage.Heard().Should().Equal(clip);
    }

    [Fact]
    public void Update_InTheSameWorld_IsNoJourney()
    {
        Surroundings town = new() { WorldId = "skyhaven", WorldKind = WorldKind.TownHub };

        new JourneyVoice(_stage.Audio).Update(town, town).Should().BeFalse();

        _stage.Heard().Should().BeEmpty();
    }
}
