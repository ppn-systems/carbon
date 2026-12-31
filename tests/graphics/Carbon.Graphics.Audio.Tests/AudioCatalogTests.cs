// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Graphics.Audio.Mixing;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Audio.Tests;

public sealed class AudioCatalogTests
{
    private static string AudioRoot => Path.Combine(RepositoryPaths.Root, "resources", "audio");

    private static AudioCatalog Shipped() => AudioCatalog.Parse(File.ReadAllText(Path.Combine(AudioRoot, "audio.json")));

    [Fact]
    public void Validate_ShippedCatalog_EveryCueFileExistsAndIdsAreLowerSnake()
    {
        AudioCatalog catalog = Shipped();

        catalog.Count.Should().BeGreaterThan(50);
        catalog.Validate(AudioRoot).Should().BeEmpty();
    }

    [Fact]
    public void Parse_ShippedCatalog_EveryBusIsKnown()
    {
        foreach (AudioCue cue in Shipped().Cues)
        {
            cue.Bus.Should().BeOneOf(AudioBus.Music, AudioBus.Sfx, AudioBus.Ambience, AudioBus.Ui);
        }
    }

    [Fact]
    public void Attribution_EveryShippedAudioFileHasALicenseEntry()
    {
        HashSet<string> credited = new(StringComparer.Ordinal);
        foreach (string line in File.ReadAllLines(Path.Combine(AudioRoot, "ATTRIBUTION.txt")))
        {
            string[] parts = line.Split(" | ");
            if (parts.Length == 5 && parts[0].EndsWith(".ogg", StringComparison.Ordinal))
            {
                parts[3].Should().Contain("CC0", $"{parts[0]} must be free for commercial use");
                credited.Add(parts[0]);
            }
        }

        foreach (string file in Directory.EnumerateFiles(AudioRoot, "*.ogg", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(AudioRoot, file).Replace('\\', '/');
            credited.Should().Contain(relative);
        }
    }

    [Fact]
    public void Decode_ShippedFiles_ClipsAndStreamsOpen()
    {
        OggAssetSource assets = new(AudioRoot);
        foreach (AudioCue cue in Shipped().Cues)
        {
            foreach (string file in cue.Files)
            {
                if (cue.Stream)
                {
                    using IPcmSource? stream = assets.OpenStream(file);
                    stream.Should().NotBeNull(file);
                    stream!.Read(new short[4096 * stream.Channels]).Should().BeGreaterThan(0);
                }
                else
                {
                    assets.TryLoadClip(file, out PcmClip clip).Should().BeTrue(file);
                    clip.Channels.Should().Be(1, $"{file}: SFX are mono so they can be panned");
                }
            }
        }
    }

    [Fact]
    public void Parse_DuckDb_ReadsNegativeAndClampsPositiveToZero()
    {
        AudioCatalog catalog = AudioCatalog.Parse(
            """{ "cues": [ { "id": "a", "files": ["a.ogg"], "duckDb": -6 }, { "id": "b", "files": ["b.ogg"], "duckDb": 3 } ] }""");

        catalog.TryGet("a", out AudioCue a).Should().BeTrue();
        a.DuckDecibels.Should().Be(-6f);
        catalog.TryGet("b", out AudioCue b).Should().BeTrue();
        b.DuckDecibels.Should().Be(0f, "ducking only ever lowers music");
    }

    [Fact]
    public void Parse_UnknownBus_Throws()
    {
        Action act = () => AudioCatalog.Parse("""{ "cues": [ { "id": "x", "files": ["a.ogg"], "bus": "loud" } ] }""");
        act.Should().Throw<FormatException>();
    }

    [Fact]
    public void Validate_FlagsMissingFilesBadIdsAndStreamedSfx()
    {
        AudioCatalog catalog = AudioCatalog.Parse(
            """{ "cues": [ { "id": "Bad-Id", "files": ["nope.ogg"], "bus": "sfx", "stream": true } ] }""");

        List<string> problems = catalog.Validate(AudioRoot);

        problems.Should().HaveCount(3);
    }
}
