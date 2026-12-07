// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Audio.Tests;

/// <summary>Guards the mastering pass (tools/audio/master_audio.py): no shipped file decodes into clipping.</summary>
public sealed class ShippedAudioLevelTests
{
    // NVorbis clips to just under 1.0, which converts to 32766.
    private const short FullScale = short.MaxValue - 1;

    private static string AudioRoot => Path.Combine(RepositoryPaths.Root, "resources", "audio");

    [Fact]
    public void Decode_EveryShippedFile_HasNoFullScaleSamples()
    {
        OggAssetSource assets = new(AudioRoot);
        List<string> clipped = [];
        foreach (string file in Directory.EnumerateFiles(AudioRoot, "*.ogg", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(AudioRoot, file).Replace('\\', '/');
            assets.TryLoadClip(relative, out PcmClip clip).Should().BeTrue(relative);
            int count = 0;
            foreach (short sample in clip.Samples)
            {
                if (sample is >= FullScale or <= -FullScale)
                {
                    count++;
                }
            }

            if (count > 0)
            {
                clipped.Add($"{relative}: {count} clipped samples");
            }
        }

        clipped.Should().BeEmpty("the decoder clamps overs to full scale, which is audible distortion; re-run tools/audio/master_audio.py");
    }
}
