// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Audio;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class HeroMovementVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Fact]
    public void Update_JumpAndLandIntoWater_PlaysTheJumpThenTheSplash()
    {
        HeroMovementVoice voice = new(_stage.Audio);
        HeroStance ground = new() { Biome = BiomeKind.LushPlains };
        HeroStance air = ground with { JumpHeight = 8f };

        voice.Update(air, ground, dead: false, 0.05f);
        string[] jump = _stage.Heard();
        voice.Update(ground with { Swim = SwimState.Wading }, air, dead: false, 0.05f);

        jump.Should().ContainSingle().Which.Should().StartWith("jump");
        _stage.Heard().Should().ContainSingle().Which.Should().StartWith("splash");
    }
}
