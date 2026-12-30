// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Audio.Environment;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class ThunderQueueTests
{
    private readonly VoiceStage _stage = new();

    [Fact]
    public void Follow_AStrikeFarAway_RollsAfterTheWayHere()
    {
        ThunderQueue thunder = new();
        Surroundings before = new() { TileSize = 32f };
        Surroundings struck = before with { LandedStrikes = 1, StrikePosition = new Vector2(32f * 20f, 0f) };

        thunder.Follow(_stage.Audio, in struck, in before, Vector2.Zero, 0.1f);
        _stage.Heard().Should().BeEmpty();
        thunder.Follow(_stage.Audio, in struck, in struck, Vector2.Zero, 1.1f);

        _stage.Heard().Should().Equal("thunder_roll");
    }
}
