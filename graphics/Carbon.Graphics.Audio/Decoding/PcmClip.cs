// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.Audio.Decoding;

/// <summary>A fully decoded clip: interleaved signed 16-bit samples.</summary>
/// <param name="Samples">Interleaved samples.</param>
/// <param name="Channels">Channel count (1 or 2).</param>
/// <param name="SampleRate">Sample rate in Hz.</param>
public sealed record PcmClip(short[] Samples, int Channels, int SampleRate);
