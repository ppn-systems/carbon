// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Graphics.Audio.Mixing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Audio.Tests;

public sealed class ClipLoadingTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public void Play_ClipNotYetDecoded_IsSilentAndPlaysOnceLoaded()
    {
        using GatedAssetSource assets = new();
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, Catalog(Cue("hit", "hit.ogg")), assets);

        engine.BeginLoadClips();
        engine.Update(0.016f);

        engine.Play("hit").IsAssigned.Should().BeFalse();
        engine.ActiveVoiceCount.Should().Be(0);
        backend.PlayCount.Should().Be(0);
        engine.IsLoading.Should().BeTrue();

        assets.Open();
        Finish(engine);

        engine.Play("hit").IsAssigned.Should().BeTrue();
        backend.PlayCount.Should().Be(1);
    }

    [Fact]
    public void BeginLoadClips_UiCuesAreUploadedFirst_InBatches()
    {
        const int others = ClipLibrary.UploadsPerUpdate * 2;
        List<AudioCue> cues = [.. Enumerable.Range(0, others).Select(i => Cue($"sfx{i}", $"sfx{i}.ogg"))];
        cues.Add(Cue("click", "click.ogg", AudioBus.Ui));
        using GatedAssetSource assets = new();
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, new AudioCatalog(cues), assets);
        engine.BeginLoadClips();
        assets.Open();
        assets.WaitForLoads(others + 1);

        int before = backend.ClipCount;
        SpinWait.SpinUntil(
            () =>
            {
                before = backend.ClipCount;
                engine.Update(0.016f);
                return backend.ClipCount > 0;
            },
            s_timeout).Should().BeTrue();

        (backend.ClipCount - before).Should().BeLessThanOrEqualTo(ClipLibrary.UploadsPerUpdate);
        engine.Play("click").IsAssigned.Should().BeTrue("UI cues load first");
        engine.Play($"sfx{others - 1}").IsAssigned.Should().BeFalse("it is in a later batch");

        Finish(engine);
        engine.LoadedClipCount.Should().Be(others + 1);
    }

    [Fact]
    public void BeginLoadClips_BrokenFiles_AreLeftOutAndEveryFileIsDecodedOnce()
    {
        AudioCatalog catalog = Catalog(
            Cue("mixed", "good.ogg", "missing.ogg", "throws.ogg"),
            Cue("broken", "throws.ogg"),
            Cue("shared", "good.ogg"));
        using GatedAssetSource assets = new();
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, catalog, assets);

        engine.BeginLoadClips();
        assets.Open();
        Finish(engine);

        engine.LoadedClipCount.Should().Be(1);
        engine.Play("mixed").IsAssigned.Should().BeTrue();
        engine.Play("shared").IsAssigned.Should().BeTrue();
        engine.Play("broken").IsAssigned.Should().BeFalse();
        assets.Loads.Should().BeEquivalentTo("good.ogg", "missing.ogg", "throws.ogg");
    }

    [Fact]
    public void Dispose_WhileLoading_ReturnsAndUploadsNothing()
    {
        using GatedAssetSource assets = new();
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, Catalog(Cue("hit", "hit.ogg")), assets);
        engine.BeginLoadClips();

        Action close = () =>
        {
            engine.Dispose();
            engine.Dispose();
        };

        close.Should().NotThrow();
        backend.ClipCount.Should().Be(0);
    }

    // A device change or a mod reload opens the new output before the old one closes. Without an output (most CI
    // machines) there is nothing to check.
    [Fact]
    public void Dispose_OlderOpenAlBackend_LeavesTheNewerOnePlaying()
    {
        if (!OpenAlAudioBackend.TryCreate(null, 2, AudioEngine.StreamCount, out OpenAlAudioBackend? older, out _))
        {
            return;
        }

        using OpenAlAudioBackend oldOutput = older!;
        OpenAlAudioBackend.TryCreate(null, 2, AudioEngine.StreamCount, out OpenAlAudioBackend? newer, out _).Should().BeTrue();
        using OpenAlAudioBackend output = newer!;

        oldOutput.Dispose();
        int clip = output.LoadClip(new short[22050], 1, 22050);
        output.PlayVoice(0, clip, 1f, 1f, 0f, looping: true);

        output.IsVoicePlaying(0).Should().BeTrue();
    }

    private static void Finish(AudioEngine engine) =>
        SpinWait.SpinUntil(
            () =>
            {
                engine.Update(0.016f);
                return !engine.IsLoading;
            },
            s_timeout).Should().BeTrue();

    private static AudioCatalog Catalog(params AudioCue[] cues) => new(cues);

    private static AudioCue Cue(string id, string file, AudioBus bus = AudioBus.Sfx) =>
        new() { Id = id, Files = new ReadOnlyCollection<string>([file]), Bus = bus };

    private static AudioCue Cue(string id, params string[] files) =>
        new() { Id = id, Files = new ReadOnlyCollection<string>(files), Bus = AudioBus.Sfx };

    /// <summary>Holds every decode until <see cref="Open"/>.</summary>
    private sealed class GatedAssetSource : IAudioAssetSource, IDisposable
    {
        private readonly ManualResetEventSlim _gate = new();
        private readonly ConcurrentQueue<string> _loads = new();

        public IEnumerable<string> Loads => _loads;

        public void Open() => _gate.Set();

        public void WaitForLoads(int count) =>
            SpinWait.SpinUntil(() => _loads.Count >= count, s_timeout).Should().BeTrue();

        public bool TryLoadClip(string file, out PcmClip clip)
        {
            _ = _gate.Wait(s_timeout);
            _loads.Enqueue(file);
            clip = new PcmClip(new short[64], 1, 22050);
            return file switch
            {
                "missing.ogg" => false,
                "throws.ogg" => throw new InvalidCastException("damaged"),
                _ => true,
            };
        }

        public IPcmSource? OpenStream(string file) => null;

        public void Dispose()
        {
            _gate.Set();
            _gate.Dispose();
        }
    }
}
