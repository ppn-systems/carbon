// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Audio;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Layered client resource-pack tests for localization overlays, vector art blueprints,
/// audio cue/OGG resolution, and mod feedback formatting (ADR-069).
/// </summary>
public sealed class ModResourcePackTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "carbon-mod-assets-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void CrimsonRelicsOverlays_LoadLocalizationAndVectorArtWithoutBreakingBaseAssets()
    {
        string repoRoot = FindRepoRoot();
        string exampleModsDir = Path.Combine(repoRoot, "examples", "mods");
        string baseLocDir = Path.Combine(repoRoot, "resources", "localization");
        string baseArtDir = Path.Combine(repoRoot, "resources", "art");

        ModAssetDirectories modAssets = ModAssetDirectories.Discover(exampleModsDir);
        modAssets.Mods.Should().ContainSingle(m => m.Manifest.Id == "crimson_relics");
        modAssets.LocalizationDirectories.Should().HaveCount(1);
        modAssets.ArtDirectories.Should().HaveCount(1);

        LocaleCatalog catalog = LocaleCatalog.Load(baseLocDir);
        foreach (string dir in modAssets.LocalizationDirectories)
        {
            _ = catalog.ApplyOverlayDirectory(dir);
        }

        Localizer localizer = new(catalog);
        localizer.SetLanguage("en").Should().BeTrue();
        localizer.Text("item.crimson_fang_blade.name").Should().Be("Crimson Fang Blade");
        localizer.Text("hud.window.app_title").Should().NotBeNullOrWhiteSpace();

        localizer.SetLanguage("vi").Should().BeTrue();
        localizer.Text("item.crimson_fang_blade.name").Should().Be("Kiếm Nanh Đỏ");
        localizer.Text("npc.relic_scholar.name").Should().Be("Học Giả Di Vật");

        VectorArtLibrary art = VectorArtLibrary.LoadFromDirectory(baseArtDir, modAssets.ArtDirectories);
        art.TryGetItem(9101u, out CompiledItemVectorArt? bladeArt).Should().BeTrue();
        bladeArt.Should().NotBeNull();
        art.TryGetItem(3u, out CompiledItemVectorArt? ironSwordArt).Should().BeTrue("base items must remain loaded");
        ironSwordArt.Should().NotBeNull();
    }

    [Fact]
    public void AudioOverlay_MergesCuesAndResolvesLatestModFileBeforeBase()
    {
        string baseDir = Path.Combine(_tempRoot, "base_audio");
        string modADir = Path.Combine(_tempRoot, "mod_a_audio");
        string modBDir = Path.Combine(_tempRoot, "mod_b_audio");
        Directory.CreateDirectory(baseDir);
        Directory.CreateDirectory(modADir);
        Directory.CreateDirectory(modBDir);

        AudioCatalog baseCat = AudioCatalog.Parse("""
            {"cues":[{"id":"ui_click","bus":"ui","files":["base.ogg"]}]}
            """);
        AudioCatalog modCat = AudioCatalog.Parse("""
            {"cues":[{"id":"crimson_roar","bus":"sfx","files":["roar.ogg"]}]}
            """);

        AudioCatalog merged = AudioCatalog.Merge(baseCat, modCat);
        merged.Count.Should().Be(2);
        merged.TryGet("ui_click", out _).Should().BeTrue();
        merged.TryGet("crimson_roar", out AudioCue cue).Should().BeTrue();
        cue.Bus.Should().Be(AudioBus.Sfx);

        // Verify LayeredAudioAssetSource checks later overlay directories before base without throwing on missing/invalid OGG.
        File.WriteAllBytes(Path.Combine(baseDir, "sound.ogg"), [0, 1, 2]);
        File.WriteAllBytes(Path.Combine(modBDir, "mod_only.ogg"), [3, 4, 5]);
        LayeredAudioAssetSource source = new(
            new OggAssetSource(baseDir),
            new OggAssetSource(modADir),
            new OggAssetSource(modBDir));
        source.TryLoadClip("missing.ogg", out _).Should().BeFalse();
        source.TryLoadClip("mod_only.ogg", out _).Should().BeFalse("invalid stub OGG returns false rather than crashing");
    }

    [Fact]
    public void CommandFeedbackFormatter_FormatsModListAndModScriptMessagesInEnAndVi()
    {
        string repoRoot = FindRepoRoot();
        LocaleCatalog catalog = LocaleCatalog.Load(Path.Combine(repoRoot, "resources", "localization"));
        ILocalizer prev = GameText.Current;
        try
        {
            Localizer loc = new(catalog);
            loc.SetLanguage("en");
            GameText.Current = loc;

            CommandFeedbackFormatter.Format(CommandFeedbackCode.ModList, ["0", ""])
                .Should().Contain("No community mods");
            CommandFeedbackFormatter.Format(CommandFeedbackCode.ModList, ["1", "crimson_relics@1.0.0"])
                .Should().Be("Active mods (1): crimson_relics@1.0.0");
            CommandFeedbackFormatter.Format(CommandFeedbackCode.ModScriptMessage, ["Relic blessing active!"])
                .Should().Be("Relic blessing active!");

            loc.SetLanguage("vi");
            CommandFeedbackFormatter.Format(CommandFeedbackCode.ModList, ["0", ""])
                .Should().Contain("Chưa tải mod");
            CommandFeedbackFormatter.Format(CommandFeedbackCode.ModList, ["1", "crimson_relics@1.0.0"])
                .Should().Contain("crimson_relics@1.0.0");
        }
        finally
        {
            GameText.Current = prev;
        }
    }

    [Fact]
    public void VfxManifestMerger_PrefersHigherPrecedenceOverlayPngOverDefiningModManifest()
    {
        string modAVfx = Path.Combine(_tempRoot, "vfx_a");
        string modBVfx = Path.Combine(_tempRoot, "vfx_b");
        Directory.CreateDirectory(modAVfx);
        Directory.CreateDirectory(modBVfx);

        string sheetA = Path.Combine(modAVfx, "custom_slash.png");
        string sheetB = Path.Combine(modBVfx, "custom_slash.png");
        File.WriteAllBytes(sheetA, [1]);
        File.WriteAllBytes(sheetB, [2]);

        File.WriteAllText(Path.Combine(modAVfx, "vfx.json"), """
            {
              "schemaVersion": 1,
              "clips": [
                {"id": 91, "code": "slash", "sheet": "custom_slash.png", "frameWidth": 32, "frameHeight": 32, "frameCount": 4, "columns": 4}
              ]
            }
            """);

        List<ResolvedVfxClip> resolved = VfxManifestMerger.Merge(baseManifest: null, baseDirectory: null, [modAVfx, modBVfx]);
        resolved.Should().ContainSingle(c => c.Id == 91);
        resolved[0].SheetPath.Should().Be(sheetB);
    }

    [Fact]
    public void LayeredAudioAssetSource_PrefersLastOverlayBeforeBaseSource()
    {
        PcmClip baseClip = new([1], 1, 44100);
        PcmClip overlayClip = new([2], 1, 44100);
        FakeAudioAssetSource baseSrc = new(("hit.ogg", baseClip), ("base.ogg", baseClip));
        FakeAudioAssetSource modSrc = new(("hit.ogg", overlayClip));

        LayeredAudioAssetSource layered = new(baseSrc, modSrc);
        layered.TryLoadClip("hit.ogg", out PcmClip resolvedHit).Should().BeTrue();
        resolvedHit.Should().BeSameAs(overlayClip);
        layered.TryLoadClip("base.ogg", out PcmClip resolvedBase).Should().BeTrue();
        resolvedBase.Should().BeSameAs(baseClip);
    }

    private sealed class FakeAudioAssetSource : IAudioAssetSource
    {
        private readonly Dictionary<string, PcmClip> _clips = new(StringComparer.Ordinal);

        public FakeAudioAssetSource(params (string File, PcmClip Clip)[] entries)
        {
            foreach ((string file, PcmClip clip) in entries)
            {
                _clips[file] = clip;
            }
        }

        public bool TryLoadClip(string file, out PcmClip clip) => _clips.TryGetValue(file, out clip!);

        public IPcmSource? OpenStream(string file) => null;
    }

    private static string FindRepoRoot()
    {
        string dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (Directory.Exists(Path.Combine(dir, "resources", "config")) &&
                Directory.Exists(Path.Combine(dir, "examples", "mods")))
            {
                return dir;
            }

            dir = Directory.GetParent(dir)?.FullName ?? string.Empty;
        }

        throw new DirectoryNotFoundException("Could not locate Carbon repository root.");
    }
}
