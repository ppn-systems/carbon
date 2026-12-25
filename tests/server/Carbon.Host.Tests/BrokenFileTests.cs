// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using Carbon.Application.Chat;
using Carbon.Configuration.Catalog;
using Carbon.Infrastructure.Config;
using Carbon.Host.Configuration;
using FluentAssertions;
using Microsoft.Extensions.Logging;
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

    [Fact]
    public void Watcher_RolesChanged_TakesThemOverWithoutReload()
    {
        RecordingLogger logger = new();
        using ConfigHotReloadWatcher watcher = new(_fixture.Config, logger);
        _fixture.Authorization.ResolveRole("moderator").HasPermission("command.ban").Should().BeFalse("the shipped moderator may not ban");

        _fixture.Edit("roles.json", root => root["roles"]!["moderator"]!["permissions"]!.AsArray().Add((JsonNode)"command.ban"));

        ReloadFixture.WaitUntil(
            () => _fixture.Authorization.ResolveRole("moderator").HasPermission("command.ban"), "the new roles apply");
    }

    [Fact]
    public void Reload_ModOverlaysRoles_LeavesThemAndSaysSo()
    {
        RecordingLogger logger = new();
        _fixture.WriteOverlay("roles.json", """{"roles":{"player":{"permissions":["*"]}}}""");

        new ConfigReloader(_fixture.Config, logger).Reload().IsTaken.Should().BeTrue();

        _fixture.Config.IgnoredOverlays.Should().Equal("test_mod/config/roles.json");
        _fixture.Authorization.ResolveRole("player").HasPermission("command.ban").Should().BeFalse();
        logger.Entries.Should().ContainSingle(entry => entry.Level == LogLevel.Warning)
            .Which.Line.Should().Contain("test_mod/config/roles.json");
    }

    [Fact]
    public void Load_ModOverlaysChat_TheOverlayCounts()
    {
        _fixture.WriteOverlay("chat.json", """{"maxTextLength":17}""");

        ConfigCatalog catalog = GameConfigStore.Load(_fixture.ConfigDirectory, modsDirectory: _fixture.ModsDirectory).Catalog;

        ChatRules.Parse(Encoding.UTF8.GetString(catalog.GetUtf8("chat"))).MaxTextLength.Should().Be(17);
    }
}
