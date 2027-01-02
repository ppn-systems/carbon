// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Audio.Tracking;
using Carbon.App.Audio.Voices.World;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class HeroMovementVoiceTests
{
    private const float Tile = 32f;
    private const float Frame = 0.05f;

    private readonly VoiceStage _stage = new();

    [Fact]
    public void Update_JumpAndLandIntoWater_PlaysTheJumpThenTheSplash()
    {
        HeroMovementVoice voice = new(_stage.Audio);
        HeroStance ground = new() { Biome = BiomeKind.LushPlains };
        HeroStance air = ground with { JumpHeight = 8f };

        voice.Update(air, ground, Tile, dead: false, 0.05f);
        string[] jump = _stage.Heard();
        voice.Update(ground with { Swim = SwimState.Wading }, air, Tile, dead: false, 0.05f);

        jump.Should().ContainSingle().Which.Should().StartWith("jump");
        _stage.Heard().Should().ContainSingle().Which.Should().StartWith("splash");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Update_IntoOrOutOfLava_SplashesAndHisses(bool into)
    {
        HeroMovementVoice voice = new(_stage.Audio);
        HeroStance ashore = new() { Biome = BiomeKind.SeaOfFire };
        HeroStance molten = ashore with { InLava = true };

        voice.Update(into ? molten : ashore, into ? ashore : molten, Tile, dead: false, Frame);

        string[] heard = _stage.Heard();
        heard.Should().HaveCount(2);
        heard.Should().Contain(cue => cue.StartsWith("splash"));
    }

    [Fact]
    public void Update_StandingStill_IsSilent()
    {
        HeroMovementVoice voice = new(_stage.Audio);
        HeroStance standing = new() { Biome = BiomeKind.LushPlains };

        for (int i = 0; i < 40; i++)
        {
            voice.Update(standing, standing, Tile, dead: false, Frame);
        }

        _stage.Heard().Should().BeEmpty();
    }

    [Theory]
    [InlineData(180f, 340f, 5)]
    [InlineData(300f, 810f, 10)]
    public void Update_Walking_StepsByTheWayWalked(float pace, float way, int steps)
    {
        HeroMovementVoice voice = new(_stage.Audio);

        this.Walk(voice, new HeroStance { Biome = BiomeKind.LushPlains }, pace, way);

        // The first step comes after half a stride, each further one a stride later.
        _stage.Sound.Count("step_").Should().Be(steps);
    }

    [Fact]
    public void Update_ALeap_CountsNothing()
    {
        HeroMovementVoice voice = new(_stage.Audio);
        HeroStance ground = new() { Biome = BiomeKind.LushPlains };

        voice.Update(ground with { Position = new Vector2(500f, 0f) }, ground, Tile, dead: false, Frame);

        _stage.Heard().Should().BeEmpty();
    }

    [Fact]
    public void Update_ABoatUnderWay_WashesAndTakesNoStep()
    {
        HeroMovementVoice voice = new(_stage.Audio);
        HeroStance ground = new() { Biome = BiomeKind.LushPlains };

        this.Walk(voice, ground with { Aboard = true }, 180f, 340f);

        _stage.Sound.Count("boat_wash").Should().Be(2);
        _stage.Sound.Count("step_").Should().Be(0);
    }

    private void Walk(HeroMovementVoice voice, HeroStance stance, float pace, float way)
    {
        HeroStance before = stance;
        for (float walked = 0f; walked < way - 0.5f; walked += pace * Frame)
        {
            HeroStance now = before with { Position = before.Position + new Vector2(pace * Frame, 0f) };
            voice.Update(now, before, Tile, dead: false, Frame);
            _stage.Audio.Update(Frame);
            before = now;
        }
    }
}
