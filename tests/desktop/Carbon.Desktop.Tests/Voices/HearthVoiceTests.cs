// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Audio.Voices.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class HearthVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Theory]
    [InlineData(WorldKind.Overworld, 1)]
    [InlineData(WorldKind.Dungeon, 0)]
    public void Update_Rain_IsHeardUnderTheSkyOnly(WorldKind kind, int loops)
    {
        HearthVoice voice = new(_stage.Audio);

        voice.Update(new Surroundings { WorldKind = kind, Rain = new Rainfall(0.8f, RainPlace.OpenSky) }, Vector2.Zero);

        _stage.Heard().Should().HaveCount(loops);
    }
}
