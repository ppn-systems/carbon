// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Creatures.Definitions;
using FluentAssertions;
using Xunit;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Tests;

public sealed class CreatureContentTests
{
    [Fact]
    public void WithSafeZoneRadius_ReturnsCopyWithoutMutatingOriginal()
    {
        SpawningConfig original = new() { SafeZoneRadius = 128f };

        SpawningConfig updated = original.WithSafeZoneRadius(1_000_000f);

        updated.Should().NotBeSameAs(original);
        updated.SafeZoneRadius.Should().Be(1_000_000f);
        original.SafeZoneRadius.Should().Be(128f);
    }

    [Fact]
    public void FindConfigDirectory_ResolvesPublishedConfigFolderNextToBinary()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"carbon-creature-cfg-{Guid.NewGuid():N}");
        string publishedConfig = Path.Combine(tempRoot, "config");
        Directory.CreateDirectory(publishedConfig);
        File.WriteAllText(Path.Combine(publishedConfig, MonsterCompiler.FileName), "{}");

        try
        {
            string? resolved = CreatureContent.FindConfigDirectory(tempRoot);

            resolved.Should().Be(publishedConfig);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void FindConfigDirectory_ResolvesRepoResourcesConfigFromNestedSubdirectory()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"carbon-creature-repo-{Guid.NewGuid():N}");
        string repoConfig = Path.Combine(tempRoot, "resources", "config");
        string nestedBin = Path.Combine(tempRoot, "artifacts", "bin", "release");
        Directory.CreateDirectory(repoConfig);
        Directory.CreateDirectory(nestedBin);
        File.WriteAllText(Path.Combine(repoConfig, MonsterCompiler.FileName), "{}");

        try
        {
            string? resolved = CreatureContent.FindConfigDirectory(nestedBin);

            resolved.Should().Be(repoConfig);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }
}
