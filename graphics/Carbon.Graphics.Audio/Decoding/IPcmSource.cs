// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Audio.Decoding;

/// <summary>An endless (looping) PCM source for streamed music and ambience.</summary>
public interface IPcmSource : IDisposable
{
    /// <summary>Gets the channel count (1 or 2).</summary>
    int Channels { get; }

    /// <summary>Gets the sample rate in Hz.</summary>
    int SampleRate { get; }

    /// <summary>Fills <paramref name="destination"/> with interleaved samples, wrapping to the start at the end.</summary>
    /// <param name="destination">Destination buffer (a whole number of frames).</param>
    /// <returns>Samples written (less than requested only when the source is empty or broken).</returns>
    int Read(Span<short> destination);
}
