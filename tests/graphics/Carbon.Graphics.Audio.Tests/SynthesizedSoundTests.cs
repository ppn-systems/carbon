// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Audio.Tests;

/// <summary>
/// The sounds of acts, fireworks, passers and boats (prompt 337), which nobody building them can hear: each file as the
/// game decodes it keeps its length, its level and clean ends.
/// </summary>
public sealed class SynthesizedSoundTests
{
    private const float LoudestWindowSeconds = 0.1f;
    private const double PeakCeilingDb = -2.5;
    private const double LevelToleranceDb = 2.0;
    private const double LengthTolerance = 0.1;

    [Theory]
    [InlineData("world/farm_till_1", 0.30, -13)]
    [InlineData("world/farm_till_2", 0.30, -13)]
    [InlineData("world/farm_sow_1", 0.25, -13)]
    [InlineData("world/farm_sow_2", 0.25, -13)]
    [InlineData("world/farm_pour_1", 0.90, -13)]
    [InlineData("world/farm_pour_2", 0.90, -13)]
    [InlineData("world/firework_rise", 0.70, -13)]
    [InlineData("world/firework_burst_1", 1.40, -11)]
    [InlineData("world/firework_burst_2", 1.40, -11)]
    [InlineData("systems/craft_done", 0.50, -14)]
    [InlineData("systems/smelt_done", 0.60, -14)]
    [InlineData("world/mount_call_1", 0.60, -13)]
    [InlineData("world/mount_call_2", 0.60, -13)]
    [InlineData("world/hoof_soft_1", 0.22, -15)]
    [InlineData("world/hoof_soft_2", 0.22, -15)]
    [InlineData("world/hoof_hard_1", 0.22, -15)]
    [InlineData("world/hoof_hard_2", 0.22, -15)]
    [InlineData("world/step_heavy_1", 0.35, -15)]
    [InlineData("world/step_heavy_2", 0.35, -15)]
    [InlineData("world/wing_beat_1", 0.30, -16)]
    [InlineData("world/wing_beat_2", 0.30, -16)]
    [InlineData("world/boat_wash_1", 0.80, -16)]
    [InlineData("world/boat_wash_2", 0.80, -16)]
    [InlineData("world/boat_wash_3", 0.80, -16)]
    public void ShippedSound_AsTheGameDecodesIt_HasItsLengthItsLevelAndCleanEnds(string name, double seconds, double loudestDb)
    {
        OggAssetSource assets = new(Path.Combine(RepositoryPaths.Root, "resources", "audio"));

        assets.TryLoadClip($"sfx/{name}.ogg", out PcmClip clip).Should().BeTrue(name);

        clip.Channels.Should().Be(1);
        short[] samples = clip.Samples;
        ((double)samples.Length / clip.SampleRate).Should().BeApproximately(seconds, seconds * LengthTolerance);
        double peak = 0;
        double sum = 0;
        int full = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double x = samples[i] / 32768.0;
            peak = Math.Max(peak, Math.Abs(x));
            sum += x;
            full += Math.Abs((int)samples[i]) >= short.MaxValue - 1 ? 1 : 0;
        }

        (20 * Math.Log10(peak)).Should().BeLessThanOrEqualTo(PeakCeilingDb);
        LoudestWindowDb(samples, (int)(LoudestWindowSeconds * clip.SampleRate)).Should().BeApproximately(loudestDb, LevelToleranceDb);
        Math.Abs(samples[0] / 32768.0).Should().BeLessThanOrEqualTo(0.01);
        Math.Abs(samples[^1] / 32768.0).Should().BeLessThanOrEqualTo(0.01);
        Math.Abs(sum / samples.Length).Should().BeLessThanOrEqualTo(0.002);
        full.Should().Be(0);
    }

    private static double LoudestWindowDb(short[] samples, int window)
    {
        window = Math.Min(window, samples.Length);
        double energy = 0;
        double loudest = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double x = samples[i] / 32768.0;
            energy += x * x;
            if (i >= window)
            {
                double gone = samples[i - window] / 32768.0;
                energy -= gone * gone;
            }

            loudest = Math.Max(loudest, energy);
        }

        return 10 * Math.Log10(loudest / window);
    }
}
