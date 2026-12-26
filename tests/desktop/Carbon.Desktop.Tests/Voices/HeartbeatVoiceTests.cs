// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Audio;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class HeartbeatVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Theory]
    [InlineData(24f, false, 1)]
    [InlineData(25f, false, 0)]
    [InlineData(10f, true, 0)]
    public void Update_BelowAQuarterWithNoWindow_Beats(float health, bool window, int beats)
    {
        HeartbeatVoice voice = new(_stage.Audio);

        voice.Update(new HeroHealth(health, 100f, Dead: false), window, 0.05f);

        _stage.Heard().Should().HaveCount(beats);
    }

    [Fact]
    public void Forget_AfterABeat_BeatsAtOnceAgain()
    {
        HeartbeatVoice voice = new(_stage.Audio);
        HeroHealth low = new(20f, 100f, Dead: false);
        voice.Update(low, false, 0.05f);
        _ = _stage.Heard();

        voice.Forget();
        voice.Update(low, false, 0.05f);

        _stage.Heard().Should().ContainSingle();
    }
}
