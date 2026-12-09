// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Configuration.Modding;
using FluentAssertions;
using Xunit;

namespace Carbon.ModTool.Tests;

public sealed class ModToolTests : IDisposable
{
    private static readonly byte[] s_minimalPngBytes =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E,
        0x44, 0xAE, 0x42, 0x60, 0x82,
    ];

    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"carbon_modtool_test_{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void ValidateAndPack_ValidModDirectoryWithPackPng_ShouldSucceedAndDiscoverViaEngine()
    {
        string modsDir = Path.Combine(_tempRoot, "mods");
        string srcDir = Path.Combine(_tempRoot, "src_sample");
        Directory.CreateDirectory(Path.Combine(srcDir, "config"));
        Directory.CreateDirectory(Path.Combine(srcDir, "scripts"));

        File.WriteAllText(
            Path.Combine(srcDir, "mod.json"),
            """{"id":"sample_pack","name":"Sample Pack","version":"1.2.3","carbonApiVersion":"1.0","enabled":true}""");
        File.WriteAllText(Path.Combine(srcDir, "config", "items.json"), """{"items":[]}""");
        File.WriteAllText(Path.Combine(srcDir, "scripts", "greet.script.json"), """{"rules":[]}""");
        File.WriteAllBytes(Path.Combine(srcDir, "pack.png"), s_minimalPngBytes);

        using StringWriter stdout = new();
        using StringWriter stderr = new();

        int validateExit = ModToolRunner.Run(["validate", srcDir], stdout, stderr);
        validateExit.Should().Be(0, stderr.ToString());
        stdout.ToString().Should().Contain("OK: sample_pack v1.2.3");

        string outArchive = Path.Combine(modsDir, "sample_pack-1.2.3.cpack");
        int packExit = ModToolRunner.Run(["pack", srcDir, "--out", outArchive], stdout, stderr);
        packExit.Should().Be(0, stderr.ToString());
        File.Exists(outArchive).Should().BeTrue();

        ModValidationReport archiveReport = ModPackValidator.ValidateArchive(outArchive);
        archiveReport.IsValid.Should().BeTrue();
        archiveReport.Warnings.Should().BeEmpty();

        DiscoveredModEntry[] discovered = ModDiscovery.DiscoverAll(modsDir, Path.Combine(_tempRoot, "cache"));
        discovered.Should().ContainSingle(e => e.Manifest.Id == "sample_pack");
        discovered[0].PackIconPath.Should().NotBeNullOrWhiteSpace();
        File.Exists(discovered[0].PackIconPath!).Should().BeTrue();
    }

    [Fact]
    public void ValidateDirectory_ShouldRejectDisallowedExtensionsBadPngAndWarnOnApiMismatch()
    {
        string modDir = Path.Combine(_tempRoot, "bad_mod");
        Directory.CreateDirectory(modDir);

        File.WriteAllText(
            Path.Combine(modDir, "mod.json"),
            """{"id":"bad_mod","name":"Bad Mod","version":"0.1.0","carbonApiVersion":"2.0","enabled":true}""");
        File.WriteAllText(Path.Combine(modDir, "payload.dll"), "not allowed");
        File.WriteAllText(Path.Combine(modDir, "pack.png"), "not a real png header");

        ModValidationReport report = ModPackValidator.ValidateDirectory(modDir);
        report.IsValid.Should().BeFalse();
        report.Errors.Should().Contain(e => e.Contains("Disallowed file extension", StringComparison.Ordinal));
        report.Errors.Should().Contain(e => e.Contains("valid PNG", StringComparison.Ordinal));
        report.Warnings.Should().ContainSingle(w => w.Contains("carbonApiVersion", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateArchive_ShouldReportMissingManifest()
    {
        string dir = Path.Combine(_tempRoot, "empty_src");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "readme.txt"), "hello");
        string zipPath = Path.Combine(_tempRoot, "missing.zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(dir, zipPath);

        ModValidationReport report = ModPackValidator.ValidateArchive(zipPath);
        report.IsValid.Should().BeFalse();
        report.Errors.Should().Contain(e => e.Contains("mod.json", StringComparison.Ordinal));
    }
}
