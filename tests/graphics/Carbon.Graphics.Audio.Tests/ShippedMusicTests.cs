// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Audio.Tests;

/// <summary>Guards the music set of docs/technical/audio.md, "Music": one dedicated source per file, within the size budget.</summary>
public sealed class ShippedMusicTests
{
    private const long MaxMusicBytes = 25_000_000;

    private static string AudioRoot => Path.Combine(RepositoryPaths.Root, "resources", "audio");

    [Fact]
    public void Attribution_EveryMusicFile_HasItsOwnSourceTrack()
    {
        List<string> sources = [];
        foreach (string line in File.ReadAllLines(Path.Combine(AudioRoot, "ATTRIBUTION.txt")))
        {
            string[] parts = line.Split(" | ");
            if (parts.Length == 5 && parts[0].StartsWith("music/", StringComparison.Ordinal))
            {
                // The note is "title: source file", optionally followed by what Carbon did to it.
                sources.Add($"{parts[2]} {parts[4].Split(" (trimmed")[0].Split(" (slowed")[0]}");
            }
        }

        sources.Should().HaveCount(Directory.GetFiles(Path.Combine(AudioRoot, "music"), "*.ogg").Length);
        sources.Should().OnlyHaveUniqueItems("a night or biome track is its own composition, not a processed copy of another");
    }

    [Fact]
    public void Music_AllFilesTogether_StayUnderTheSizeBudget()
    {
        long bytes = new DirectoryInfo(Path.Combine(AudioRoot, "music")).GetFiles("*.ogg").Sum(file => file.Length);

        bytes.Should().BeLessThan(MaxMusicBytes);
    }
}
