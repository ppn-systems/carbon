// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Audio.Decoding;

namespace Carbon.Graphics.Audio.Tests;

/// <summary>Assets whose clips last a given time (silent), for duration-dependent behaviour such as ducking.</summary>
internal sealed class LongClipAssetSource(float seconds) : IAudioAssetSource
{
    private const int SampleRate = 22050;

    public bool TryLoadClip(string file, out PcmClip clip)
    {
        clip = new PcmClip(new short[(int)(seconds * SampleRate)], 1, SampleRate);
        return true;
    }

    public IPcmSource? OpenStream(string file) => new FakeAssetSource().OpenStream(file);
}
