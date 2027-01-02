// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json.Nodes;
using System.Threading;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Audio;
using Carbon.App.Audio.Environment;
using Carbon.App.Audio.Playback;
using Carbon.App.Audio.Tracking;
using Carbon.App.Hud.Settings;
using Carbon.App.Hud.Settings.Pages;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Audio;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Graphics.Audio.Mixing;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class AudioSettingsAndDirectorTests
{
    private static readonly string s_audioRoot = Path.Combine(RepositoryPaths.Root, "resources", "audio");

    [Fact]
    public void UiSettings_AudioSettings_RoundTrip()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-audio-{Guid.NewGuid():N}.ini");
        try
        {
            UiSettings defaults = new();
            defaults.Audio.MuteWhenUnfocused.Should().BeTrue("muting in the background is on by default");
            defaults.Audio.MusicEnabled.Should().BeTrue();
            defaults.Audio.CombatMusic.Should().BeTrue();

            UiSettingsStore store = new(path);
            AudioSettings audio = store.Settings.Audio;
            (audio.MasterVolume, audio.MusicVolume, audio.SfxVolume, audio.AmbienceVolume, audio.UiVolume) = (55, 0, 35, 90, 10);
            (audio.MusicEnabled, audio.MuteAll, audio.MuteWhenUnfocused, audio.CombatMusic) = (false, true, false, false);
            audio.AudioDevice = "OpenAL Soft on Speakers";
            store.Save(audio);

            UiSettings loaded = SettingsFiles.Load(path);
            loaded.Audio.MasterVolume.Should().Be(55);
            loaded.Audio.MusicVolume.Should().Be(0);
            loaded.Audio.SfxVolume.Should().Be(35);
            loaded.Audio.AmbienceVolume.Should().Be(90);
            loaded.Audio.UiVolume.Should().Be(10);
            loaded.Audio.MusicEnabled.Should().BeFalse();
            loaded.Audio.MuteAll.Should().BeTrue();
            loaded.Audio.MuteWhenUnfocused.Should().BeFalse();
            loaded.Audio.CombatMusic.Should().BeFalse();
            loaded.Audio.AudioDevice.Should().Be("OpenAL Soft on Speakers");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UiSettings_OutOfRangeVolume_IsClamped()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-audio-{Guid.NewGuid():N}.ini");
        try
        {
            File.WriteAllText(path, "audio.master_volume = 250\naudio.sfx_volume = -4\naudio.music_volume = loud\n");
            UiSettings loaded = SettingsFiles.Load(path);
            loaded.Audio.MasterVolume.Should().Be(100);
            loaded.Audio.SfxVolume.Should().Be(0);
            loaded.Audio.MusicVolume.Should().Be(new UiSettings().Audio.MusicVolume, "garbage keeps the default");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SettingsModal_AudioPage_SlidersTogglesAndDevice()
    {
        string tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"carbon-audio-test-{System.Guid.NewGuid():N}.ini");
        try
        {
            UiSettingsStore store = new(tempPath);
            UiSettings settings = store.Settings;
            SettingsModalWidget modal = new(store);
            modal.Audio.Devices = ["Speakers", "Headphones"];
            modal.HandleClick(CenterOf(SettingsRects.MenuAudio(1280, 720)), 1280, 720, default)
                .Should().Be(SettingsModalAction.SettingChanged);
            modal.CurrentPage.Should().Be(SettingsPage.Audio);

            RectangleF master = SettingsRects.AudioRow(1280, 720, 0);
            modal.HandleClick(new Vector2(master.X + (master.Width * 0.5f), master.Y + 10f), 1280, 720, default);
            settings.Audio.MasterVolume.Should().Be(50);

            RectangleF music = SettingsRects.AudioRow(1280, 720, 1);
            modal.HandleClick(new Vector2(music.X + 1f, music.Y + 10f), 1280, 720, default);
            settings.Audio.MusicVolume.Should().Be(0);

            for (int row = 5; row <= 8; row++)
            {
                modal.HandleClick(CenterOf(SettingsRects.AudioRow(1280, 720, row)), 1280, 720, default);
            }

            settings.Audio.MusicEnabled.Should().BeFalse();
            settings.Audio.MuteAll.Should().BeTrue();
            settings.Audio.MuteWhenUnfocused.Should().BeFalse();
            settings.Audio.CombatMusic.Should().BeFalse();

            RectangleF device = SettingsRects.AudioRow(1280, 720, 9);
            modal.HandleClick(CenterOf(device), 1280, 720, default);
            settings.Audio.AudioDevice.Should().Be("Speakers");
            modal.HandleClick(CenterOf(device), 1280, 720, default);
            modal.HandleClick(CenterOf(device), 1280, 720, default);
            settings.Audio.AudioDevice.Should().BeEmpty("cycles back to the system default");

            modal.HandleEscape().Should().BeTrue();
            modal.CurrentPage.Should().Be(SettingsPage.Menu);
        }
        finally
        {
            if (System.IO.File.Exists(tempPath))
            {
                System.IO.File.Delete(tempPath);
            }
        }
    }

    [Theory]
    [InlineData("OpenAL Soft on Speakers (Realtek Audio)", "Speakers (Realtek Audio)")]
    [InlineData("Built-in Output", "Built-in Output")]
    public void SettingsAudioPage_DeviceName_IsShownWithoutTheLibraryName(string device, string shown) =>
        SettingsAudioRows.ReadableDeviceName(device).ToString().Should().Be(shown);

    [Fact]
    public void GameAudio_Apply_SettingsReachTheMixerLive()
    {
        using GameAudio audio = SilentAudio();
        audio.Apply(new AudioSettings { MasterVolume = 100, SfxVolume = 0, MusicEnabled = false, MuteWhenUnfocused = true });
        audio.Engine.Mix.GetGain(AudioBus.Sfx).Should().Be(0f);
        audio.Engine.Mix.GetGain(AudioBus.Music).Should().Be(0f);
        audio.Engine.Mix.GetGain(AudioBus.Ui).Should().BeGreaterThan(0f);

        audio.SetWindowFocused(false);
        audio.Engine.Mix.GetGain(AudioBus.Ui).Should().Be(0f);
    }

    [Fact]
    public void GameAudio_Create_WithoutCatalogOrDevice_DoesNotThrow()
    {
        Action act = () =>
        {
            using GameAudio audio = GameAudio.Create(Path.Combine(Path.GetTempPath(), "no-such-audio-root"), new AudioSettings(), static _ => { });
            audio.Play("ui_click");
            audio.Update(0.016f);
        };

        act.Should().NotThrow();
    }

    [Fact]
    public void Director_MusicFollowsZoneBiomeDayNight()
    {
        using GameAudio audio = SilentAudio();
        WorldSoundDirector director = new(audio);

        director.Update(Frame(WorldKind.TownHub, BiomeKind.LushPlains), [], 0.016f);
        director.DesiredMusic.Should().Be("music_town");

        WorldSoundFrame desertNight = Frame(WorldKind.Overworld, BiomeKind.DuneDesert);
        desertNight.Around = desertNight.Around with { Night = true };
        director.Update(desertNight, [], 0.016f);
        director.DesiredMusic.Should().Be("music_arid_night");
        director.DesiredAmbience.Should().Be("amb_desert");
    }

    [Fact]
    public void Director_LocalStrikeStartsCombatMusic_ThenItFadesBack()
    {
        using GameAudio audio = SilentAudio();
        WorldSoundDirector director = new(audio);
        WorldSoundFrame frame = Frame(WorldKind.Overworld, BiomeKind.LushPlains);
        director.Update(frame, [], 0.016f);

        director.OnStrikeContact(new StrikeImpactEvent(1, 2, Vector2.Zero, 5f, 50f, false, false, IsLocalAttacker: true, IsLocalVictim: false));
        director.Update(frame, [], 0.016f);
        director.DesiredMusic.Should().Be("music_combat");

        for (int i = 0; i < 40; i++)
        {
            director.Update(frame, [], 0.25f);
        }

        director.DesiredMusic.Should().Be("music_temperate_day");
    }

    [Fact]
    public void Director_WoundedBossNearby_EngagesBossMusic_CombatMusicOffKeepsExploration()
    {
        using GameAudio audio = SilentAudio();
        WorldSoundDirector director = new(audio);
        WorldSoundFrame frame = Frame(WorldKind.Overworld, BiomeKind.AncientForest);
        RemoteEntityView boss = new(77, EntityKind.Monster, "boss", new Vector2(100f, 0f), Vector2.Zero, 20f, 400f, 1000f, Rank: MonsterRank.Boss);

        director.Update(frame, [boss], 0.016f);
        director.BossEngaged.Should().BeTrue();
        director.DesiredMusic.Should().Be("music_boss");

        director.OnStrikeContact(new StrikeImpactEvent(1, 77, boss.Position, 400f, 1000f, false, IsKilled: true, IsLocalAttacker: true, IsLocalVictim: false));
        director.BossEngaged.Should().BeFalse();

        audio.Apply(new AudioSettings { CombatMusic = false });
        director.Update(frame, [boss], 0.016f);
        director.DesiredMusic.Should().Be("music_temperate_day");
    }

    [Fact]
    public void Director_BossGoneBeforeItsKillingBlowIsShown_PlaysTheDeathCueOnce()
    {
#pragma warning disable CA2000 // GameAudio owns the engine, the engine owns the backend; the GameAudio is disposed.
        CountingAudioBackend backend = new();
        using GameAudio audio = GameAudio.FromEngine(new AudioEngine(backend, AudioCatalog.Parse(OnlyCue("combat_boss_death")), new OggAssetSource(s_audioRoot)));
#pragma warning restore CA2000
        audio.Engine.LoadClips();
        WorldSoundDirector director = new(audio);
        WorldSoundFrame frame = Frame(WorldKind.Overworld, BiomeKind.AncientForest);
        RemoteEntityView boss = new(77, EntityKind.Monster, "boss", new Vector2(100f, 0f), Vector2.Zero, 20f, 400f, 1000f, Rank: MonsterRank.Boss);
        StrikeImpactEvent kill = new(1, 77, boss.Position, 400f, 1000f, false, IsKilled: true, IsLocalAttacker: true, IsLocalVictim: false);
        director.Update(frame, [boss], 0.016f);
        director.Update(frame, [], 0.1f);
        int before = backend.VoicesStarted;

        director.OnStrikeContact(kill);
        director.OnStrikeContact(kill);

        (backend.VoicesStarted - before).Should().Be(1, "the only cue in this catalog is the boss's death");
    }

    [Theory]
    [InlineData("tower", false)]
    [InlineData("rift", false)]
    [InlineData("warfield", false)]
    [InlineData("overworld", true)]
    public void Director_Journey_SoundsTheAirshipOnlyOutsideAnArena(string destination, bool airship)
    {
        foreach ((string from, string to) in new[] { ("skyhaven", destination), (destination, "skyhaven") })
        {
            // A catalogue holding only the airship: a voice starts when that cue is asked for, and for no other.
            JsonNode cue = JsonNode.Parse(File.ReadAllText(Path.Combine(s_audioRoot, "audio.json")))!["cues"]!.AsArray()
                .Single(node => node!["id"]!.GetValue<string>() == AudioCueIds.Airship)!;
            AudioCatalog catalog = AudioCatalog.Parse($"{{\"cues\":[{cue.ToJsonString()}]}}");
#pragma warning disable CA2000 // GameAudio owns the engine, the engine owns the backend.
            CountingAudioBackend backend = new();
            AudioEngine engine = new(backend, catalog, new OggAssetSource(s_audioRoot));
            using GameAudio audio = GameAudio.FromEngine(engine);
#pragma warning restore CA2000
            _ = engine.LoadClips();
            WorldSoundDirector director = new(audio);
            WorldSoundFrame frame = Frame(WorldKind.TownHub, BiomeKind.LushPlains);
            frame.Around = frame.Around with { WorldId = from };
            director.Update(frame, [], 0.016f);

            frame.Around = frame.Around with { WorldId = to };
            director.Update(frame, [], 0.016f);

            backend.VoicesStarted.Should().Be(airship ? 1 : 0, $"{from} to {to}");
        }
    }

    [Fact]
    public void Director_DeathStopsMusic()
    {
        using GameAudio audio = SilentAudio();
        WorldSoundDirector director = new(audio);
        WorldSoundFrame frame = Frame(WorldKind.Overworld, BiomeKind.LushPlains);
        director.Update(frame, [], 0.016f);
        frame.Health = frame.Health with { Dead = true };
        director.Update(frame, [], 0.016f);
        director.DesiredMusic.Should().BeNull();
    }

    [Fact]
    public void Director_Update_SteadyState_AllocatesNothing()
    {
        using GameAudio audio = SilentAudio();
        WorldSoundDirector director = new(audio);
        WorldSoundFrame frame = Frame(WorldKind.Overworld, BiomeKind.LushPlains);
        frame.Around = frame.Around with { Fires = new NearbyFires(null, Vector2.Zero), TileSize = 32f };
        List<RemoteEntityView> remotes = [new(5, EntityKind.Projectile, "arrow", Vector2.One, Vector2.Zero, 2f, 1f, 1f)];
        director.Update(frame, remotes, 0.016f);

        AllocationResult window = AllocationProbe.Measure(500, warmupIterations: 500, i =>
        {
            frame.Stance = frame.Stance with { Position = new Vector2(i % 40, 0f), JumpHeight = i % 20 < 5 ? 4f : 0f };
            director.Update(frame, remotes, 0.016f);
        });

        window.Bytes.Should().Be(0, $"the director runs every frame ({window})");
    }

    [Fact]
    public void GameAudio_ReloadOverlaysWhileLoading_NewEngineLoadsEveryClip()
    {
        string overlay = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        _ = Directory.CreateDirectory(overlay);
        try
        {
            using GameAudio audio = GameAudio.Create(s_audioRoot, new AudioSettings(), static _ => { });
            AudioEngine first = audio.Engine;

            audio.ReloadOverlays([overlay], new AudioSettings());

            audio.Engine.Should().NotBeSameAs(first);
            SpinWait.SpinUntil(
                () =>
                {
                    audio.Update(0.016f);
                    return !audio.Engine.IsLoading;
                },
                TimeSpan.FromSeconds(60)).Should().BeTrue();
            audio.Engine.LoadedClipCount.Should().BeGreaterThan(100);
        }
        finally
        {
            Directory.Delete(overlay, recursive: true);
        }
    }

    // The shipped catalog cut down to one cue, so that a voice says which cue it was.
    private static string OnlyCue(string id)
    {
        JsonObject catalog = JsonNode.Parse(File.ReadAllText(Path.Combine(s_audioRoot, "audio.json")))!.AsObject();
        JsonArray cues = catalog["cues"]!.AsArray();
        for (int i = cues.Count - 1; i >= 0; i--)
        {
            if ((string?)cues[i]!["id"] != id)
            {
                cues.RemoveAt(i);
            }
        }

        return catalog.ToJsonString();
    }

    private static GameAudio SilentAudio()
    {
        AudioCatalog catalog = AudioCatalog.Parse(File.ReadAllText(Path.Combine(s_audioRoot, "audio.json")));
#pragma warning disable CA2000 // GameAudio owns the engine, the engine owns the backend; callers dispose GameAudio.
        return GameAudio.FromEngine(new AudioEngine(new NullAudioBackend(), catalog, new OggAssetSource(s_audioRoot)));
#pragma warning restore CA2000
    }

    private static WorldSoundFrame Frame(WorldKind kind, BiomeKind biome) => new()
    {
        Stance = new HeroStance { Biome = biome, Action = ActionState.None },
        Around = new Surroundings { WorldKind = kind, WorldId = kind == WorldKind.TownHub ? "skyhaven" : "overworld" },
    };

    private static Vector2 CenterOf(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    [Fact]
    public void Director_StatusTransitions_AndStructureSiege_PlayCuesWithoutAllocating()
    {
#pragma warning disable CA2000 // GameAudio owns the engine, which disposes backend.
        SpyAudioBackend backend = new();
        AudioCatalog catalog = AudioCatalog.Parse(File.ReadAllText(Path.Combine(s_audioRoot, "audio.json")));
        using GameAudio audio = GameAudio.FromEngine(new AudioEngine(backend, catalog, new OggAssetSource(s_audioRoot)));
#pragma warning restore CA2000
        audio.Engine.LoadClips();
        WorldSoundDirector director = new(audio);

        WorldSoundFrame frame = Frame(WorldKind.Overworld, BiomeKind.LushPlains);
        RemoteEntityView slime = new(88UL, EntityKind.Monster, "slime", new Vector2(64f, 0f), Vector2.Zero, 8f, 30f, 100f);
        RemoteEntityView[] initialRemotes = [slime];
        director.Update(frame, initialRemotes, 0.016f);

        int afterWarmup = backend.VoicesStarted;

        // Local slimed transition plays status_slimed once.
        frame.Stance = frame.Stance with { Effects = ActorVisualEffectMask.Slimed };
        director.Update(frame, initialRemotes, 0.016f);
        backend.VoicesStarted.Should().Be(afterWarmup + 1);

        // Remote slime entering war_haste plays status_war_haste once.
        RemoteEntityView enragedSlime = slime with { VisualEffects = ActorVisualEffectMask.WarHaste };
        RemoteEntityView[] enragedRemotes = [enragedSlime];
        director.Update(frame, enragedRemotes, 0.016f);
        backend.VoicesStarted.Should().Be(afterWarmup + 2);

        // Monster siege hit on a player structure plays structure_siege_hit.
        director.OnPropImpact(
            new PropImpactEvent(2, 3, new Vector2(80f, 112f), MapPropKind.None, PropCategory.Structure, 10f, 90f, 100f, 0, IsDestroyed: false, WasTierBlocked: false),
            isLocalStrike: false);
        backend.VoicesStarted.Should().Be(afterWarmup + 3);

        // Steady-state status tracking with remote monsters stays 0-alloc.
        AllocationResult window = AllocationProbe.Measure(400, warmupIterations: 400, _ =>
            director.Update(frame, enragedRemotes, 0.016f));
        window.Bytes.Should().Be(0, $"remote status tracking allocates nothing per frame ({window})");
    }

    [Fact]
    public void Director_FishingBite_SplashesOnceWhenTheServerSaysSo()
    {
#pragma warning disable CA2000 // GameAudio owns the engine, which disposes backend.
        SpyAudioBackend backend = new();
        AudioCatalog catalog = AudioCatalog.Parse(File.ReadAllText(Path.Combine(s_audioRoot, "audio.json")));
        using GameAudio audio = GameAudio.FromEngine(new AudioEngine(backend, catalog, new OggAssetSource(s_audioRoot)));
#pragma warning restore CA2000
        audio.Engine.LoadClips();
        WorldSoundDirector director = new(audio);
        WorldSoundFrame frame = Frame(WorldKind.Overworld, BiomeKind.LushPlains);
        frame.Line = frame.Line with { View = new FishingView(FishingPhase.Waiting, 2, 0) };
        director.Update(frame, [], 0.016f);
        int waiting = backend.VoicesStarted;

        director.Update(frame, [], 0.016f);
        backend.VoicesStarted.Should().Be(waiting, "a waiting line is quiet");
        frame.Line = frame.Line with { View = new FishingView(FishingPhase.Bite, 2, 0) };
        director.Update(frame, [], 0.016f);
        director.Update(frame, [], 0.016f);

        backend.VoicesStarted.Should().Be(waiting + 1, "one bite, one splash");
    }

    [Fact]
    public void Director_FishingContest_ReelsWhileTheFishIsHeldAndSaysWhenItSlipsAndBreaksFree()
    {
#pragma warning disable CA2000 // GameAudio owns the engine, which disposes backend.
        SpyAudioBackend backend = new();
        AudioCatalog catalog = AudioCatalog.Parse(File.ReadAllText(Path.Combine(s_audioRoot, "audio.json")));
        using GameAudio audio = GameAudio.FromEngine(new AudioEngine(backend, catalog, new OggAssetSource(s_audioRoot)));
#pragma warning restore CA2000
        audio.Engine.LoadClips();
        WorldSoundDirector director = new(audio);
        WorldSoundFrame frame = Frame(WorldKind.Overworld, BiomeKind.LushPlains);
        director.Update(frame, [], 0.016f);
        int quiet = backend.VoicesStarted;

        // The engine's own clock ends the cues' cooldowns.
        void Step(float seconds)
        {
            audio.Engine.Update(seconds);
            director.Update(frame, [], seconds);
        }

        frame.Line = frame.Line with { View = new FishingView(FishingPhase.Fighting, 2, 0) };
        for (int i = 0; i < 4; i++)
        {
            Step(0.2f);
        }

        backend.VoicesStarted.Should().Be(quiet + 4, "the reel clicks while the fish is held");
        frame.Line = frame.Line with { Slipping = true };
        Step(0.2f);
        Step(0.2f);
        backend.VoicesStarted.Should().Be(quiet + 5, "one slip, and no reel while the fish is off");

        frame.Line = frame.Line with { View = new FishingView(FishingPhase.Lost, 2, 0), Slipping = false };
        director.Update(frame, [], 0.016f);
        Step(0.5f);
        backend.VoicesStarted.Should().Be(quiet + 6, "the line snaps once");
    }

    [Fact]
    public void Director_FishingCast_IsHeardWhenItIsSeen()
    {
#pragma warning disable CA2000 // GameAudio owns the engine, which disposes backend.
        SpyAudioBackend backend = new();
        AudioCatalog catalog = AudioCatalog.Parse(File.ReadAllText(Path.Combine(s_audioRoot, "audio.json")));
        using GameAudio audio = GameAudio.FromEngine(new AudioEngine(backend, catalog, new OggAssetSource(s_audioRoot)));
#pragma warning restore CA2000
        audio.Engine.LoadClips();
        WorldSoundDirector director = new(audio);
        WorldSoundFrame frame = Frame(WorldKind.Overworld, BiomeKind.LushPlains);
        director.Update(frame, [], 0.016f);
        int quiet = backend.VoicesStarted;

        frame.Line = frame.Line with { View = new FishingView(FishingPhase.Waiting, 2, 0) };
        frame.Line = frame.Line with { LandsAfter = 0.5f };
        director.Update(frame, [], 0.016f);
        director.Update(frame, [], 0.2f);
        backend.VoicesStarted.Should().Be(quiet, "the float is still in the air");
        director.Update(frame, [], 0.31f);
        director.Update(frame, [], 0.5f);
        backend.VoicesStarted.Should().Be(quiet + 1, "one landing");

        frame.Line = frame.Line with { View = new FishingView(FishingPhase.Bite, 2, 0) };
        director.Update(frame, [], 0.016f);
        frame.Line = frame.Line with { View = new FishingView(FishingPhase.Caught, 2, 0) };
        frame.Line = frame.Line with { BreaksAfter = 0.25f };
        director.Update(frame, [], 0.016f);
        int drawnIn = backend.VoicesStarted;
        director.Update(frame, [], 0.3f);
        director.Update(frame, [], 0.3f);
        backend.VoicesStarted.Should().Be(drawnIn + 1, "one lift, as the fish breaks out");

        frame.Line = frame.Line with { View = new FishingView(FishingPhase.Bite, 2, 0) };
        director.Update(frame, [], 0.016f);
        int bitten = backend.VoicesStarted;
        frame.Line = frame.Line with { View = new FishingView(FishingPhase.Missed, 2, 0) };
        director.Update(frame, [], 0.016f);
        director.Update(frame, [], 0.016f);
        backend.VoicesStarted.Should().Be(bitten + 1, "one snap");
    }

    [Theory]
    [InlineData(MapPropKind.GreatRock, 1)]
    [InlineData(MapPropKind.Boulder, 0)]
    public void Director_ARockThatBreaks_SplitsWithItsOwnSound_OnlyWhenItIsAGreatRock(MapPropKind kind, int heard)
    {
        // A catalogue of the split alone, so that nothing else a breaking rock plays is heard.
        JsonNode cues = JsonNode.Parse(File.ReadAllText(Path.Combine(s_audioRoot, "audio.json")))!;
        cues["cues"] = new JsonArray(cues["cues"]!.AsArray().Single(node => node!["id"]!.GetValue<string>() == AudioCueIds.RockSplit)!.DeepClone());
#pragma warning disable CA2000 // GameAudio owns the engine, which disposes backend.
        SpyAudioBackend backend = new();
        using GameAudio audio = GameAudio.FromEngine(
            new AudioEngine(backend, AudioCatalog.Parse(cues.ToJsonString()), new OggAssetSource(s_audioRoot)));
#pragma warning restore CA2000
        audio.Engine.LoadClips();
        WorldSoundDirector director = new(audio);

        director.OnPropImpact(
            new PropImpactEvent(2, 3, new Vector2(80f, 112f), kind, PropCategory.Mineral, 10f, 0f, 100f, 2, IsDestroyed: true, WasTierBlocked: false),
            isLocalStrike: true);

        backend.VoicesStarted.Should().Be(heard);
    }

    private sealed class SpyAudioBackend : IAudioBackend
    {
        private int _nextClipId = 1;
        public bool IsAvailable => true;
        public string DeviceName => "spy";
        public int VoicesStarted { get; private set; }
        public int LoadClip(ReadOnlySpan<short> pcm, int channels, int sampleRate) => _nextClipId++;
        public void PlayVoice(int voice, int clip, float gain, float pitch, float pan, bool looping) => this.VoicesStarted++;
        public void UpdateVoice(int voice, float gain, float pan) { }
        public void StopVoice(int voice) { }
        public bool IsVoicePlaying(int voice) => false;
        public void StartStream(int stream, int channels, int sampleRate) { }
        public int FreeStreamBuffers(int stream) => 4;
        public void QueueStream(int stream, ReadOnlySpan<short> pcm) { }
        public void SetStreamGain(int stream, float gain) { }
        public void StopStream(int stream) { }
        public void Dispose() { }
    }
}
