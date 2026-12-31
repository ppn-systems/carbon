// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Audio.Voices.Combat;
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
}
