// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Host.Configuration;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The host's own watcher takes a broken file and the server goes on with what it had.</summary>
public sealed class BrokenFileTests : IDisposable
{
    private readonly ReloadFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void Watcher_SkillsWrittenAsNull_KeepsTheOldManifestAndTakesTheRepair()
    {
        uint before = _fixture.Config.ManifestVersion;
        RecordingLogger logger = new();
        using ConfigHotReloadWatcher watcher = new(_fixture.Config, logger);

        string original = _fixture.Read("skills.json");
        _fixture.Edit("skills.json", root => root["skills"] = null);

        logger.WaitFor(static line => line.Contains("skills", StringComparison.Ordinal));
        _fixture.Config.ManifestVersion.Should().Be(before);

        File.WriteAllText(_fixture.PathOf("skills.json"), original.Replace("\"skills\"", "\"skills\" ", StringComparison.Ordinal));
        _fixture.Edit("progression.json", root => root["experience"]!["kill"]!["levelDifference"]!["graceLevels"] = 9);

        ReloadFixture.WaitUntil(() => _fixture.Config.ManifestVersion == before + 1, "the repaired folder is taken");
    }

    [Fact]
    public void Watcher_ModScriptWithRulesWrittenAsNull_KeepsTheOldManifest()
    {
        uint before = _fixture.Config.ManifestVersion;
        RecordingLogger logger = new();
        using ConfigHotReloadWatcher watcher = new(_fixture.Config, logger);

        _fixture.WriteScript("""{"version":1,"rules":null}""");
        _fixture.Edit("progression.json", root => root["experience"]!["kill"]!["levelDifference"]!["graceLevels"] = 9);

        logger.WaitFor(static line => line.Contains("rules", StringComparison.OrdinalIgnoreCase));
        _fixture.Config.ManifestVersion.Should().Be(before);
    }
}
