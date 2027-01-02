// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.ObjectModel;
using System.IO;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Graphics.Audio.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Audio.Tests;

/// <summary>Streamed music and ambience go on past the end of their file and keep the output fed (ADR-057), on shipped files.</summary>
public sealed class StreamDeckTests
{
    private const string Bed = "ambience/cave.ogg";
    private const string Track = "music/menu.ogg";

    private static string AudioRoot => Path.Combine(RepositoryPaths.Root, "resources", "audio");

    [Fact]
    public void Read_ShippedBedForThreeTimesItsLength_FillsEveryReadAndStartsOver()
    {
        OggAssetSource assets = new(AudioRoot);
        assets.TryLoadClip(Bed, out PcmClip clip).Should().BeTrue();
        using IPcmSource stream = assets.OpenStream(Bed)!;
        short[] chunk = new short[StreamDeck.ChunkFrames * stream.Channels];
        short[] head = new short[chunk.Length];

        long total = 0;
        while (total < clip.Samples.Length * 3L)
        {
            stream.Read(chunk).Should().Be(chunk.Length, $"read at sample {total} of a {clip.Samples.Length} sample bed");
            if (total == 0)
            {
                chunk.CopyTo(head, 0);
            }

            // The chunk that holds the first wrap continues with the start of the file.
            if (total <= clip.Samples.Length && total + chunk.Length > clip.Samples.Length)
            {
                int wrap = (int)(clip.Samples.Length - total);
                chunk.AsSpan(wrap).ToArray().Should().Equal(head.AsSpan(0, chunk.Length - wrap).ToArray());
            }

            total += chunk.Length;
        }
    }

    [Fact]
    public void Read_StereoChunkLargerThanTheScratch_FillsAll()
    {
        using IPcmSource stream = new OggAssetSource(AudioRoot).OpenStream(Track)!;

        stream.Channels.Should().Be(2);
        stream.Read(new short[8192]).Should().Be(8192);
    }

    [Fact]
    public void Read_FileWithoutAudio_GivesUp()
    {
        string root = Directory.CreateTempSubdirectory("carbon-audio-").FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(root, "empty.ogg"), HeaderPages(File.ReadAllBytes(Path.Combine(AudioRoot, Bed))));
            using IPcmSource? stream = new OggAssetSource(root).OpenStream("empty.ogg");

            stream.Should().NotBeNull("the headers alone open");
            stream!.Read(new short[StreamDeck.ChunkFrames * stream.Channels]).Should().Be(0);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(Track, 0.050)] // Needs full chunks: half of one lasts 46 ms.
    [InlineData(Track, 0.150)] // Needs two refills a frame: one chunk lasts 93 ms.
    public void Update_SlowFramesInRealTime_NeverRunsEmpty(string file, double frameSeconds)
    {
        using FakeAudioBackend backend = new();
        using StreamDeck deck = new(backend, new OggAssetSource(AudioRoot), 0);
        deck.Play(Cue(file), 0.5f, new Random(1));

        for (int frame = 0; frame < 200; frame++)
        {
            deck.Update((float)frameSeconds, 1f);
            backend.Advance(frameSeconds);
        }

        backend.Underruns.Should().Be(0);
    }

    private static AudioCue Cue(string file) => new()
    {
        Id = "bed",
        Files = new ReadOnlyCollection<string>([file]),
        Stream = true,
    };

    // The Vorbis headers end at the first page that carries audio (granule position above zero).
    private static byte[] HeaderPages(byte[] ogg)
    {
        int page = 0;
        while (BitConverter.ToInt64(ogg, page + 6) <= 0)
        {
            int segments = ogg[page + 26];
            int length = 27 + segments;
            for (int i = 0; i < segments; i++)
            {
                length += ogg[page + 27 + i];
            }

            page += length;
        }

        return ogg[..page];
    }
}
