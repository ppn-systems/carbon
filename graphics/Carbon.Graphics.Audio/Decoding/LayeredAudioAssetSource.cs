// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Audio.Decoding;

/// <summary>
/// Composable <see cref="IAudioAssetSource"/> decorator probing overlay sources in reverse load order before
/// falling back to a base audio source (ADR-069).
/// </summary>
public sealed class LayeredAudioAssetSource : IAudioAssetSource
{
    private readonly IAudioAssetSource _baseSource;
    private readonly IAudioAssetSource[] _overlays;

    /// <summary>Creates a layered audio source checking <paramref name="overlays"/> (last-added wins) before <paramref name="baseSource"/>.</summary>
    public LayeredAudioAssetSource(IAudioAssetSource baseSource, params ReadOnlySpan<IAudioAssetSource> overlays)
    {
        _baseSource = baseSource ?? throw new ArgumentNullException(nameof(baseSource));
        _overlays = overlays.ToArray();
    }

    /// <inheritdoc />
    public bool TryLoadClip(string file, out PcmClip clip)
    {
        for (int i = _overlays.Length - 1; i >= 0; i--)
        {
            if (_overlays[i].TryLoadClip(file, out clip))
            {
                return true;
            }
        }

        return _baseSource.TryLoadClip(file, out clip);
    }

    /// <inheritdoc />
    public IPcmSource? OpenStream(string file)
    {
        for (int i = _overlays.Length - 1; i >= 0; i--)
        {
            if (_overlays[i].OpenStream(file) is { } stream)
            {
                return stream;
            }
        }

        return _baseSource.OpenStream(file);
    }
}
