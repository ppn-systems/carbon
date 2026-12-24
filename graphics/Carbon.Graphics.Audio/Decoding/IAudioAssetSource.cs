// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.Audio.Decoding;

/// <summary>Resolves catalog file names to decoded clips and streams.</summary>
public interface IAudioAssetSource
{
    /// <summary>Decodes a whole file. Called from several worker threads at once.</summary>
    /// <param name="file">File path relative to the audio root.</param>
    /// <param name="clip">The decoded clip.</param>
    /// <returns><see langword="true"/> on success.</returns>
    bool TryLoadClip(string file, out PcmClip clip);

    /// <summary>Opens a looping stream.</summary>
    /// <param name="file">File path relative to the audio root.</param>
    /// <returns>The stream, or <see langword="null"/> when it cannot be opened.</returns>
    IPcmSource? OpenStream(string file);
}
