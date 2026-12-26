// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
using Carbon.Testing;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>Every way <c>monsters.json</c> and <c>spawning.json</c> are refused, with type and whole message.</summary>
public sealed class RuleDocumentRefusalTests
{
    private const string Recordings = "tests/engine/Carbon.Creatures.Tests/Recordings/";

    [Fact]
    public void Monsters_EachSpoiledCopy_IsRefusedAsRecorded() =>
        RefusalRecording.Verify(
            Recordings + "monsters.refusals.txt",
            File.ReadAllText(RepositoryPaths.ConfigFile("monsters.json")),
            json => MonsterCompiler.LoadFromJson(json));

    [Fact]
    public void Spawning_EachSpoiledCopy_IsRefusedAsRecorded() =>
        RefusalRecording.Verify(
            Recordings + "spawning.refusals.txt",
            File.ReadAllText(RepositoryPaths.ConfigFile("spawning.json")),
            json => SpawningCompiler.LoadFromJson(json));
}
