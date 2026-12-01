// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Audio.Mixing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Audio.Tests;

public sealed class MixingTests
{
    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(-6f, 0.501f)]
    [InlineData(-20f, 0.1f)]
    public void DecibelsToLinear_KnownLevels_MatchesTable(float db, float linear) =>
        VolumeMath.DecibelsToLinear(db).Should().BeApproximately(linear, 0.001f);

    [Fact]
    public void LinearToDecibels_RoundTripsAndSilenceIsMinusInfinity()
    {
        VolumeMath.LinearToDecibels(VolumeMath.DecibelsToLinear(-12f)).Should().BeApproximately(-12f, 0.001f);
        VolumeMath.LinearToDecibels(0f).Should().Be(float.NegativeInfinity);
    }

    [Fact]
    public void SliderToGain_EndsAreSilenceAndUnity_AndRisesMonotonically()
    {
        VolumeMath.SliderToGain(0).Should().Be(0f);
        VolumeMath.SliderToGain(100).Should().BeApproximately(1f, 1e-5f);
        VolumeMath.SliderToGain(150).Should().BeApproximately(1f, 1e-5f, "clamped");
        VolumeMath.SliderToGain(1).Should().BeApproximately(VolumeMath.DecibelsToLinear(VolumeMath.MinDecibels), 1e-6f);
        float previous = 0f;
        for (int p = 1; p <= 100; p++)
        {
            float gain = VolumeMath.SliderToGain(p);
            gain.Should().BeGreaterThan(previous);
            previous = gain;
        }
    }

    [Fact]
    public void GetGain_BusTimesMaster()
    {
        AudioMix mix = new();
        mix.SetVolumePercent(AudioBus.Master, 50);
        mix.SetVolumePercent(AudioBus.Sfx, 80);
        mix.GetGain(AudioBus.Sfx).Should().BeApproximately(VolumeMath.SliderToGain(50) * VolumeMath.SliderToGain(80), 1e-6f);
        mix.GetGain(AudioBus.Master).Should().BeApproximately(VolumeMath.SliderToGain(50), 1e-6f);
    }

    [Fact]
    public void GetGain_MuteAllSilencesEveryBus()
    {
        AudioMix mix = new() { MuteAll = true };
        foreach (AudioBus bus in new[] { AudioBus.Master, AudioBus.Music, AudioBus.Sfx, AudioBus.Ambience, AudioBus.Ui })
        {
            mix.GetGain(bus).Should().Be(0f);
        }

        mix.MuteAll = false;
        mix.GetGain(AudioBus.Ui).Should().BeGreaterThan(0f);
    }

    [Fact]
    public void GetGain_MusicOffSilencesOnlyMusic()
    {
        AudioMix mix = new() { MusicEnabled = false };
        mix.GetGain(AudioBus.Music).Should().Be(0f);
        mix.GetGain(AudioBus.Sfx).Should().BeGreaterThan(0f);
    }

    [Fact]
    public void GetGain_UnfocusedWindowMutesOnlyWhenEnabled()
    {
        AudioMix mix = new() { WindowFocused = false };
        mix.GetGain(AudioBus.Sfx).Should().Be(0f, "mute when unfocused is on by default");
        mix.MuteWhenUnfocused = false;
        mix.GetGain(AudioBus.Sfx).Should().BeGreaterThan(0f);
    }

    [Fact]
    public void SetVolumePercent_ZeroBusIsSilent()
    {
        AudioMix mix = new();
        mix.SetVolumePercent(AudioBus.Ambience, 0);
        mix.GetGain(AudioBus.Ambience).Should().Be(0f);
        mix.GetVolumePercent(AudioBus.Ambience).Should().Be(0);
    }
}
